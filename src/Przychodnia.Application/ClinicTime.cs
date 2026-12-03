namespace Przychodnia.Application;

public static class ClinicTime
{
    public static readonly TimeZoneInfo Zone = Resolve();

    public static string Describe(string title, DateTime startsAtUtc)
    {
        var utc = startsAtUtc.Kind == DateTimeKind.Utc
            ? startsAtUtc
            : DateTime.SpecifyKind(startsAtUtc, DateTimeKind.Utc);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
        return $"{title}: {local:dd.MM.yyyy HH:mm}";
    }

    private static TimeZoneInfo Resolve()
    {
        foreach (var id in new[] { "Europe/Warsaw", "Central European Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }
}
