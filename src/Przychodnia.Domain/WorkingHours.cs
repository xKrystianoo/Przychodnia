namespace Przychodnia.Domain;

public sealed class WorkingHours
{
    private WorkingHours()
    {
    }

    public Guid Id { get; private set; }
    public Guid DoctorId { get; private set; }
    public DayOfWeek Day { get; private set; }
    public TimeOnly Start { get; private set; }
    public TimeOnly End { get; private set; }

    public static WorkingHours Create(Guid doctorId, DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        if (end <= start)
        {
            throw new DomainException("Godzina końca pracy musi być późniejsza niż początek.");
        }

        return new WorkingHours
        {
            Id = Guid.NewGuid(),
            DoctorId = doctorId,
            Day = day,
            Start = start,
            End = end
        };
    }

    public bool Covers(DateTime startUtc, DateTime endUtc, TimeZoneInfo zone)
    {
        var start = TimeZoneInfo.ConvertTimeFromUtc(AsUtc(startUtc), zone);
        var end = TimeZoneInfo.ConvertTimeFromUtc(AsUtc(endUtc), zone);

        if (start.Date != end.Date || start.DayOfWeek != Day)
        {
            return false;
        }

        var startsAt = TimeOnly.FromDateTime(start);
        var endsAt = TimeOnly.FromDateTime(end);
        return startsAt >= Start && endsAt <= End && endsAt > startsAt;
    }

    private static DateTime AsUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
