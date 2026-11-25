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
    public string Specialization { get; private set; } = "";

    public static Doctor Create(Guid userId, string specialization)
    {
        if (string.IsNullOrWhiteSpace(specialization))
        {
            throw new DomainException("Lekarz musi mieć specjalizację.");
        }

        return new Doctor
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Specialization = specialization.Trim()
        };
    }
}
