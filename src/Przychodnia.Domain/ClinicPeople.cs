namespace Przychodnia.Domain;

public sealed class UserAccount
{
    private UserAccount()
    {
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = "";
    public string PasswordHash { get; private set; } = "";
    public string FullName { get; private set; } = "";
    public UserRole Role { get; private set; }

    public static UserAccount Create(string email, string passwordHash, string fullName, UserRole role)
    {
        return new UserAccount
        {
            Id = Guid.NewGuid(),
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            FullName = fullName.Trim(),
            Role = role
        };
    }
}

public sealed class Patient
{
    private Patient()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }

    public static Patient Create(Guid userId)
    {
        return new Patient { Id = Guid.NewGuid(), UserId = userId };
    }
}

public sealed class Doctor
{
    private Doctor()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Title { get; private set; } = "";
    public string Specialization { get; private set; } = "";
    public string City { get; private set; } = "";
    public string ClinicName { get; private set; } = "";
    public string Street { get; private set; } = "";
    public string Bio { get; private set; } = "";

    public static Doctor Create(
        Guid userId,
        string specialization,
        string title,
        string city,
        string clinicName,
        string street,
        string bio)
    {
        if (string.IsNullOrWhiteSpace(specialization))
        {
            throw new DomainException("Lekarz musi mieć specjalizację.");
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(clinicName))
        {
            throw new DomainException("Profil lekarza wymaga tytułu, miasta i przychodni.");
        }

        return new Doctor
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title.Trim(),
            Specialization = specialization.Trim(),
            City = city.Trim(),
            ClinicName = clinicName.Trim(),
            Street = (street ?? "").Trim(),
            Bio = (bio ?? "").Trim()
        };
    }
}
