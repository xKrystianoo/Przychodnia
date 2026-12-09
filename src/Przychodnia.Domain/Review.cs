namespace Przychodnia.Domain;

public sealed class Review
{
    private Review()
    {
    }

    public Guid Id { get; private set; }
    public Guid PatientId { get; private set; }
    public Guid DoctorId { get; private set; }
    public int Stars { get; private set; }
    public string Text { get; private set; } = "";
    public DateTime CreatedAt { get; private set; }

    public static Review Write(Guid patientId, Guid doctorId, int stars, string text, DateTime nowUtc)
    {
        if (patientId == Guid.Empty || doctorId == Guid.Empty)
        {
            throw new DomainException("Opinia wymaga pacjenta i lekarza.");
        }

        return new Review
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            DoctorId = doctorId,
            Stars = CheckedStars(stars),
            Text = CheckedText(text),
            CreatedAt = AsUtc(nowUtc)
        };
    }

    public void Revise(int stars, string text, DateTime nowUtc)
    {
        Stars = CheckedStars(stars);
        Text = CheckedText(text);
        CreatedAt = AsUtc(nowUtc);
    }

    private static int CheckedStars(int stars)
    {
        if (stars is < 1 or > 5)
        {
            throw new DomainException("Ocena musi mieć od 1 do 5 gwiazdek.");
        }

        return stars;
    }

    private static string CheckedText(string? text)
    {
        var value = (text ?? "").Trim();
        if (value.Length < 3)
        {
            throw new DomainException("Opinia jest za krótka.");
        }

        if (value.Length > 1000)
        {
            throw new DomainException("Opinia jest za długa.");
        }

        return value;
    }

    private static DateTime AsUtc(DateTime value)
    {
        return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
