using Microsoft.AspNetCore.Identity;
using Przychodnia.Application;

namespace Przychodnia.Infrastructure.Security;

public sealed class PasswordHasherAdapter : IPasswordHasher
{
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password)
    {
        return _hasher.HashPassword(new object(), password);
    }

    public bool Verify(string hash, string password)
    {
        return _hasher.VerifyHashedPassword(new object(), hash, password) != PasswordVerificationResult.Failed;
    }
}

public sealed class SystemClinicClock : IClinicClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
