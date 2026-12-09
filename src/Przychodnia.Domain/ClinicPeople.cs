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
    public string? AvatarData { get; private set; }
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

    public void Rename(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainException("Imię i nazwisko są wymagane.");
        }

        FullName = fullName.Trim();
    }

    public void Rename(string firstName, string lastName)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
        {
            throw new DomainException("Imię i nazwisko są wymagane.");
        }

        FullName = $"{firstName.Trim()} {lastName.Trim()}";
    }

    public void ChangeEmail(string email)
    {
        var value = (email ?? "").Trim().ToLowerInvariant();
        var at = value.IndexOf('@');
        if (at <= 0 || at != value.LastIndexOf('@') || !value[(at + 1)..].Contains('.'))
        {
            throw new DomainException("Podaj prawidłowy adres e-mail.");
        }

        Email = value;
    }

    public void ChangePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("Hasło jest wymagane.");
        }

        PasswordHash = passwordHash;
    }

    public void SetAvatar(string? dataUrl)
    {
        if (string.IsNullOrWhiteSpace(dataUrl))
        {
            AvatarData = null;
            return;
        }

        var value = dataUrl.Trim();
        if (value.StartsWith("/doctors/", StringComparison.Ordinal)
            && value.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
            && value.Length <= 80
            && !value.Contains("..", StringComparison.Ordinal))
        {
            AvatarData = value;
            return;
        }

        if (!value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) || value.Length > 250_000)
        {
            throw new DomainException("Zdjęcie jest za duże albo w złym formacie. Wybierz mniejszy plik.");
        }

        AvatarData = value;
    }
}

public sealed class Patient
{
    private Patient()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Phone { get; private set; } = "";
    public DateOnly? DateOfBirth { get; private set; }

    public static Patient Create(Guid userId)
    {
        return new Patient { Id = Guid.NewGuid(), UserId = userId, Phone = "" };
    }

    public void SetPhone(string? phone)
    {
        var value = (phone ?? "").Trim();
        if (value.Length > 40)
        {
            throw new DomainException("Telefon jest za długi.");
        }

        Phone = value;
    }

    public void SetDateOfBirth(DateOnly? date)
    {
        if (date is DateOnly value && (value.Year < 1900 || value > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))))
        {
            throw new DomainException("Data urodzenia jest nieprawidłowa.");
        }

        DateOfBirth = date;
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
    public decimal VisitPrice { get; private set; }

    public static Doctor Create(
        Guid userId,
        string specialization,
        string title,
        string city,
        string clinicName,
        string street,
        string bio,
        decimal visitPrice)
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
            Bio = (bio ?? "").Trim(),
            VisitPrice = CheckedPrice(visitPrice)
        };
    }

    public void SetVisitPrice(decimal visitPrice)
    {
        VisitPrice = CheckedPrice(visitPrice);
    }

    private static decimal CheckedPrice(decimal visitPrice)
    {
        if (visitPrice < 1 || visitPrice > 5000)
        {
            throw new DomainException("Cena wizyty jest poza zakresem.");
        }

        return decimal.Round(visitPrice, 2);
    }

    public void Update(string title, string specialization, string city, string clinicName, string street, string bio)
    {
        if (string.IsNullOrWhiteSpace(specialization))
        {
            throw new DomainException("Lekarz musi mieć specjalizację.");
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(clinicName))
        {
            throw new DomainException("Profil lekarza wymaga tytułu, miasta i przychodni.");
        }

        Title = title.Trim();
        Specialization = specialization.Trim();
        City = city.Trim();
        ClinicName = clinicName.Trim();
        Street = (street ?? "").Trim();
        Bio = (bio ?? "").Trim();
    }
}
