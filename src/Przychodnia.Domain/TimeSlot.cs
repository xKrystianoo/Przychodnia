namespace Przychodnia.Domain;

public sealed class TimeSlot
{
    private TimeSlot()
    {
    }

    public Guid Id { get; private set; }
    public Guid DoctorId { get; private set; }
    public DateTime StartsAt { get; private set; }
    public DateTime EndsAt { get; private set; }
    public bool IsBooked { get; private set; }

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

        IsBooked = true;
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
