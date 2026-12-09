using Przychodnia.Domain;

namespace Przychodnia.Domain.Tests;

public class AccountSettingsTests
{
    [Fact]
    public void Pacjent_zmienia_imie_email_haslo_i_date_urodzenia()
    {
        var user = UserAccount.Create("jan@demo.pl", "stary-hash", "Jan Kowalski", UserRole.Patient);

        user.Rename("Anna", "Nowak");
        user.ChangeEmail("  Anna.Nowak@Demo.pl ");
        user.ChangePasswordHash("nowy-hash");

        Assert.Equal("Anna Nowak", user.FullName);
        Assert.Equal("anna.nowak@demo.pl", user.Email);
        Assert.Equal("nowy-hash", user.PasswordHash);
        Assert.Throws<DomainException>(() => user.Rename("Anna", " "));
        Assert.Throws<DomainException>(() => user.ChangeEmail("bez-malpy"));
        Assert.Throws<DomainException>(() => user.ChangePasswordHash(" "));

        var patient = Patient.Create(user.Id);
        patient.SetDateOfBirth(new DateOnly(1990, 3, 15));
        Assert.Equal(new DateOnly(1990, 3, 15), patient.DateOfBirth);
        patient.SetDateOfBirth(null);
        Assert.Null(patient.DateOfBirth);
        Assert.Throws<DomainException>(() => patient.SetDateOfBirth(new DateOnly(1800, 1, 1)));
        Assert.Throws<DomainException>(() => patient.SetDateOfBirth(new DateOnly(2999, 1, 1)));
    }
}
