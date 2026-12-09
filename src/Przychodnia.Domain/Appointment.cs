namespace Przychodnia.Domain;

public sealed class Appointment
{
    private Appointment()
    {
    }

    public Guid Id { get; private set; }
    public Guid PatientId { get; private set; }
    public Guid DoctorId { get; private set; }
    public Guid SlotId { get; private set; }
    public DateTime StartsAt { get; private set; }
    public DateTime EndsAt { get; private set; }
    public AppointmentStatus Status { get; private set; }
    public string? Diagnosis { get; private set; }
    public string? Recommendations { get; private set; }
    public DateTime? RecordedAt { get; private set; }

    public static Appointment Schedule(Guid patientId, TimeSlot slot, DateTime nowUtc)
    {
        return Schedule(patientId, slot, nowUtc, requireHold: false);
    }

    public static Appointment Schedule(Guid patientId, TimeSlot slot, DateTime nowUtc, bool requireHold)
    {
        if (patientId == Guid.Empty)
        {
            throw new DomainException("Rezerwacja wymaga pacjenta.");
        }

        if (slot.StartsAt <= AsUtc(nowUtc))
        {
            throw new DomainException("Nie można rezerwować terminu, który już minął.");
        }

        slot.ReleaseExpiredHold(nowUtc);
        if (slot.HasActiveHold(nowUtc) && !slot.HasActiveHold(patientId, nowUtc))
        {
            throw new DomainException("Termin jest w trakcie płatności innego pacjenta.");
        }

        if (requireHold && !slot.IsBooked && !slot.HasActiveHold(patientId, nowUtc))
        {
            throw new DomainException("Czas na płatność minął albo termin nie został potwierdzony.");
        }

        slot.MarkBooked();
        slot.ClearHold();

        return new Appointment
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            DoctorId = slot.DoctorId,
            SlotId = slot.Id,
            StartsAt = AsUtc(slot.StartsAt),
            EndsAt = AsUtc(slot.EndsAt),
            Status = AppointmentStatus.Scheduled
        };
    }

    public void Complete(string diagnosis, string recommendations, DateTime recordedAtUtc)
    {
        EnsureScheduled("Zakończyć można tylko zaplanowaną wizytę.");

        if (string.IsNullOrWhiteSpace(diagnosis))
        {
            throw new DomainException("Zakończenie wizyty wymaga diagnozy.");
        }

        if (string.IsNullOrWhiteSpace(recommendations))
        {
            throw new DomainException("Zakończenie wizyty wymaga zaleceń.");
        }

        Status = AppointmentStatus.Completed;
        Diagnosis = diagnosis.Trim();
        Recommendations = recommendations.Trim();
        RecordedAt = AsUtc(recordedAtUtc);
    }

    public void Cancel(TimeSlot slot)
    {
        EnsureScheduled("Anulować można tylko zaplanowaną wizytę.");
        EnsureSameSlot(slot);
        Status = AppointmentStatus.Cancelled;
        slot.Release();
    }

    public static Appointment ImportCompleted(
        Guid patientId,
        TimeSlot slot,
        string diagnosis,
        string recommendations,
        DateTime recordedAtUtc)
    {
        slot.MarkBooked();
        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            DoctorId = slot.DoctorId,
            SlotId = slot.Id,
            StartsAt = AsUtc(slot.StartsAt),
            EndsAt = AsUtc(slot.EndsAt),
            Status = AppointmentStatus.Scheduled
        };
        appointment.Complete(diagnosis, recommendations, recordedAtUtc);
        return appointment;
    }

    public void MarkNoShow()
    {
        EnsureScheduled("Nieobecność można oznaczyć tylko dla zaplanowanej wizyty.");
        Status = AppointmentStatus.NoShow;
    }

    private void EnsureScheduled(string message)
    {
        if (Status != AppointmentStatus.Scheduled)
        {
            throw new DomainException(message);
        }
    }

    private void EnsureSameSlot(TimeSlot slot)
    {
        if (slot.Id != SlotId)
        {
            throw new DomainException("Anulowanie dotyczy innego terminu niż wizyta.");
        }
    }

    private static DateTime AsUtc(DateTime value)
    {
        return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
