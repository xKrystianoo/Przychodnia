using Przychodnia.Domain;

namespace Przychodnia.Domain.Tests;

public class AppointmentRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 24, 8, 0, 0, DateTimeKind.Utc);
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.Utc;

    [Fact]
    public void Rezerwacja_zapisuje_poczatek_i_koniec_jako_UTC()
    {
        var start = new DateTime(2026, 11, 24, 10, 0, 0, DateTimeKind.Unspecified);
        var appointment = Appointment.Schedule(Guid.NewGuid(), SlotAt(start), Now);

        Assert.Equal(DateTimeKind.Utc, appointment.StartsAt.Kind);
        Assert.Equal(DateTimeKind.Utc, appointment.EndsAt.Kind);
        Assert.Equal(start.AddMinutes(30), appointment.EndsAt);
    }

    [Fact]
    public void Rezerwacja_wolnego_slotu_ustawia_Scheduled_i_blokuje_termin()
    {
        var patientId = Guid.NewGuid();
        var slot = FutureSlot();

        var appointment = Appointment.Schedule(patientId, slot, Now);

        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
        Assert.Equal(patientId, appointment.PatientId);
        Assert.Equal(slot.Id, appointment.SlotId);
        Assert.True(slot.IsBooked);
        Assert.Null(appointment.Diagnosis);
    }

    [Fact]
    public void Druga_rezerwacja_tego_samego_slotu_jest_odrzucona()
    {
        var slot = FutureSlot();
        Appointment.Schedule(Guid.NewGuid(), slot, Now);

        var error = Assert.Throws<SlotAlreadyBookedException>(() => Appointment.Schedule(Guid.NewGuid(), slot, Now));

        Assert.Equal("Termin jest już zajęty.", error.Message);
    }

    [Fact]
    public void Slot_poza_godzinami_pracy_nie_powstaje()
    {
        var doctorId = Guid.NewGuid();
        var start = new DateTime(2026, 11, 24, 13, 0, 0, DateTimeKind.Utc);
        var hours = new[]
        {
            WorkingHours.Create(doctorId, DayOfWeek.Tuesday, new TimeOnly(8, 0), new TimeOnly(12, 0))
        };

        var error = Assert.Throws<DomainException>(() => TimeSlot.Open(doctorId, start, start.AddMinutes(30), hours, Zone));

        Assert.Equal("Termin jest poza godzinami pracy lekarza.", error.Message);
    }

    [Fact]
    public void Nie_mozna_rezerwowac_terminu_z_przeszlosci()
    {
        var start = new DateTime(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);
        var slot = SlotAt(start);

        var error = Assert.Throws<DomainException>(() => Appointment.Schedule(Guid.NewGuid(), slot, start.AddMinutes(1)));

        Assert.Equal("Nie można rezerwować terminu, który już minął.", error.Message);
        Assert.False(slot.IsBooked);
    }

    [Fact]
    public void Zakonczenie_zapisuje_diagnoze_i_zalecenia()
    {
        var appointment = ScheduledVisit();

        appointment.Complete("Nadciśnienie", "Kontrola za miesiąc", Now.AddHours(5));

        Assert.Equal(AppointmentStatus.Completed, appointment.Status);
        Assert.Equal("Nadciśnienie", appointment.Diagnosis);
        Assert.Equal("Kontrola za miesiąc", appointment.Recommendations);
        Assert.NotNull(appointment.RecordedAt);
    }

    [Fact]
    public void Zakonczenie_bez_diagnozy_albo_zalecen_jest_odrzucone()
    {
        var withoutDiagnosis = ScheduledVisit();
        var withoutAdvice = ScheduledVisit();

        Assert.Throws<DomainException>(() => withoutDiagnosis.Complete("  ", "Kontrola", Now));
        Assert.Throws<DomainException>(() => withoutAdvice.Complete("Infekcja", "", Now));
        Assert.Equal(AppointmentStatus.Scheduled, withoutDiagnosis.Status);
        Assert.Equal(AppointmentStatus.Scheduled, withoutAdvice.Status);
    }

    [Fact]
    public void Anulowanie_zwalnia_slot_i_jest_niedozwolone_po_zakonczeniu()
    {
        var slot = FutureSlot();
        var appointment = Appointment.Schedule(Guid.NewGuid(), slot, Now);

        appointment.Cancel(slot);

        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
        Assert.False(slot.IsBooked);
        Assert.Throws<DomainException>(() => appointment.Complete("Diagnoza", "Zalecenia", Now));
    }

    [Fact]
    public void Nieobecnosc_jest_tylko_ze_stanu_Scheduled_i_nie_zwalnia_slotu()
    {
        var slot = FutureSlot();
        var appointment = Appointment.Schedule(Guid.NewGuid(), slot, Now);

        appointment.MarkNoShow();

        Assert.Equal(AppointmentStatus.NoShow, appointment.Status);
        Assert.True(slot.IsBooked);
        Assert.Throws<DomainException>(() => appointment.Cancel(slot));
        Assert.Throws<DomainException>(() => appointment.MarkNoShow());
    }

    [Fact]
    public void Hold_trwa_10_minut_i_potem_wygasa()
    {
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var slot = FutureSlot();
        var until = Now.Add(TimeSlot.PaymentWindow);

        slot.Hold(owner, until, Now);

        var blocked = Assert.Throws<DomainException>(() => Appointment.Schedule(other, slot, Now.AddMinutes(9)));
        Assert.Equal("Termin jest w trakcie płatności innego pacjenta.", blocked.Message);
        Assert.False(slot.IsBooked);

        slot.ReleaseExpiredHold(until);
        var taken = Appointment.Schedule(other, slot, until);

        Assert.Equal(other, taken.PatientId);
        Assert.True(slot.IsBooked);
        Assert.Null(slot.HeldByPatientId);
        Assert.Null(slot.HeldUntil);
    }

    [Fact]
    public void Drugi_pacjent_nie_przejmuje_aktywnego_holdu()
    {
        var slot = FutureSlot();
        var until = Now.Add(TimeSlot.PaymentWindow);
        slot.Hold(Guid.NewGuid(), until, Now);

        var error = Assert.Throws<DomainException>(() => slot.Hold(Guid.NewGuid(), until, Now.AddMinutes(1)));

        Assert.Equal("Termin jest w trakcie płatności innego pacjenta.", error.Message);
    }

    [Fact]
    public void Wlasciciel_holdu_oplaca_i_zwalnia_blokade()
    {
        var owner = Guid.NewGuid();
        var slot = FutureSlot();
        slot.Hold(owner, Now.Add(TimeSlot.PaymentWindow), Now);

        var appointment = Appointment.Schedule(owner, slot, Now.AddMinutes(3), requireHold: true);

        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
        Assert.True(slot.IsBooked);
        Assert.Null(slot.HeldByPatientId);
    }

    [Fact]
    public void Platnosc_bez_holdu_nie_rezerwuje_terminu()
    {
        var slot = FutureSlot();

        var error = Assert.Throws<DomainException>(() => Appointment.Schedule(Guid.NewGuid(), slot, Now, requireHold: true));

        Assert.Equal("Czas na płatność minął albo termin nie został potwierdzony.", error.Message);
        Assert.False(slot.IsBooked);
    }

    [Fact]
    public void Zamkniecie_jednej_godziny_zostawia_slot_i_blokuje_rezerwacje()
    {
        var slot = FutureSlot();
        var id = slot.Id;

        slot.Close("Szkolenie", Now);

        Assert.Equal(id, slot.Id);
        Assert.True(slot.IsClosed);
        Assert.Equal("Szkolenie", slot.Note);
        var blocked = Assert.Throws<DomainException>(() => Appointment.Schedule(Guid.NewGuid(), slot, Now));
        Assert.Equal("Ten termin jest zamknięty przez lekarza.", blocked.Message);
        Assert.False(slot.IsBooked);

        slot.Reopen();
        Assert.False(slot.IsClosed);
        Appointment.Schedule(Guid.NewGuid(), slot, Now);
        Assert.True(slot.IsBooked);
        Assert.Equal(id, slot.Id);

        var held = FutureSlot();
        held.Hold(Guid.NewGuid(), Now.Add(TimeSlot.PaymentWindow), Now);
        var duringPayment = Assert.Throws<DomainException>(() => held.Close("Przerwa", Now));
        Assert.Equal("Nie można zamknąć terminu, który jest w trakcie płatności.", duringPayment.Message);
        Assert.False(held.IsClosed);
        Assert.NotNull(held.HeldByPatientId);

        var booked = FutureSlot();
        Appointment.Schedule(Guid.NewGuid(), booked, Now);
        var duringVisit = Assert.Throws<DomainException>(() => booked.Close(null, Now));
        Assert.Equal("Nie można zamknąć terminu, który ma wizytę.", duringVisit.Message);
        Assert.True(booked.IsBooked);
        Assert.False(booked.IsClosed);
    }

    private static Appointment ScheduledVisit()
    {
        return Appointment.Schedule(Guid.NewGuid(), FutureSlot(), Now);
    }

    private static TimeSlot FutureSlot()
    {
        return SlotAt(Now.AddHours(3));
    }

    private static TimeSlot SlotAt(DateTime start)
    {
        var doctorId = Guid.NewGuid();
        var hours = new[]
        {
            WorkingHours.Create(doctorId, start.DayOfWeek, new TimeOnly(0, 0), new TimeOnly(23, 0))
        };
        return TimeSlot.Open(doctorId, start, start.AddMinutes(30), hours, Zone);
    }
}
