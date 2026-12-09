namespace Przychodnia.Domain;

public sealed class TimeSlot
{
    private TimeSlot()
    {
    }

    public static readonly TimeSpan PaymentWindow = TimeSpan.FromMinutes(10);

    public Guid Id { get; private set; }
    public Guid DoctorId { get; private set; }
    public DateTime StartsAt { get; private set; }
    public DateTime EndsAt { get; private set; }
    public bool IsBooked { get; private set; }
    public bool IsClosed { get; private set; }
    public string? Note { get; private set; }
    public Guid? HeldByPatientId { get; private set; }
    public DateTime? HeldUntil { get; private set; }

    public static TimeSlot Open(
        Guid doctorId,
        DateTime startsAtUtc,
        DateTime endsAtUtc,
        IEnumerable<WorkingHours> hours,
        TimeZoneInfo zone)
    {
        if (endsAtUtc <= startsAtUtc)
        {
            throw new DomainException("Koniec terminu musi być późniejszy niż początek.");
        }

        if (!hours.Any(hour => hour.DoctorId == doctorId && hour.Covers(startsAtUtc, endsAtUtc, zone)))
        {
            throw new DomainException("Termin jest poza godzinami pracy lekarza.");
        }

        return new TimeSlot
        {
            Id = Guid.NewGuid(),
            DoctorId = doctorId,
            StartsAt = AsUtc(startsAtUtc),
            EndsAt = AsUtc(endsAtUtc),
            IsBooked = false
        };
    }

    public void MarkBooked()
    {
        if (IsBooked)
        {
            throw new SlotAlreadyBookedException();
        }

        if (IsClosed)
        {
            throw new DomainException("Ten termin jest zamknięty przez lekarza.");
        }

        IsBooked = true;
    }

    public void Close(string? note, DateTime nowUtc)
    {
        ReleaseExpiredHold(nowUtc);
        if (IsBooked)
        {
            throw new DomainException("Nie można zamknąć terminu, który ma wizytę.");
        }

        if (HasActiveHold(nowUtc))
        {
            throw new DomainException("Nie można zamknąć terminu, który jest w trakcie płatności.");
        }

        IsClosed = true;
        SetNote(note);
    }

    public void Reopen()
    {
        IsClosed = false;
    }

    public void SetNote(string? note)
    {
        var value = (note ?? "").Trim();
        if (value.Length > 200)
        {
            throw new DomainException("Notatka może mieć najwyżej 200 znaków.");
        }

        Note = value.Length == 0 ? null : value;
    }

    public bool HasActiveHold(DateTime nowUtc)
    {
        return HeldByPatientId is not null && HeldUntil is DateTime until && until > AsUtc(nowUtc);
    }

    public bool HasActiveHold(Guid patientId, DateTime nowUtc)
    {
        return HasActiveHold(nowUtc) && HeldByPatientId == patientId;
    }

    public void Hold(Guid patientId, DateTime untilUtc, DateTime nowUtc)
    {
        if (patientId == Guid.Empty)
        {
            throw new DomainException("Rezerwacja wymaga pacjenta.");
        }

        ReleaseExpiredHold(nowUtc);
        if (IsBooked)
        {
            throw new SlotAlreadyBookedException();
        }

        if (IsClosed)
        {
            throw new DomainException("Ten termin jest zamknięty przez lekarza.");
        }

        if (HasActiveHold(nowUtc) && HeldByPatientId != patientId)
        {
            throw new DomainException("Termin jest w trakcie płatności innego pacjenta.");
        }

        if (untilUtc <= nowUtc)
        {
            throw new DomainException("Czas płatności musi być w przyszłości.");
        }

        HeldByPatientId = patientId;
        HeldUntil = AsUtc(untilUtc);
    }

    public void ReleaseHold(Guid patientId, DateTime nowUtc)
    {
        ReleaseExpiredHold(nowUtc);
        if (HeldByPatientId is null)
        {
            return;
        }

        if (HeldByPatientId != patientId)
        {
            throw new DomainException("To nie jest Twoja płatność.");
        }

        ClearHold();
    }

    public void ReleaseExpiredHold(DateTime nowUtc)
    {
        if (HeldUntil is DateTime until && until <= AsUtc(nowUtc))
        {
            ClearHold();
        }
    }

    public void ClearHold()
    {
        HeldByPatientId = null;
        HeldUntil = null;
    }

    public void Release()
    {
        IsBooked = false;
    }

    private static DateTime AsUtc(DateTime value)
    {
        return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
