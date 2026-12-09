using Przychodnia.Domain;

namespace Przychodnia.Domain.Tests;

public class OpinionTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Pacjent_zapisuje_lekarza()
    {
        var patientId = Guid.NewGuid();
        var doctorId = Guid.NewGuid();

        var saved = SavedDoctor.Create(patientId, doctorId);

        Assert.Equal(patientId, saved.PatientId);
        Assert.Equal(doctorId, saved.DoctorId);
        Assert.Throws<DomainException>(() => SavedDoctor.Create(Guid.Empty, doctorId));
    }

    [Fact]
    public void Pacjent_wystawia_jedna_opinie()
    {
        var patientId = Guid.NewGuid();
        var doctorId = Guid.NewGuid();

        var review = Review.Write(patientId, doctorId, 5, "Spokojna wizyta i jasne zalecenia.", Now);

        Assert.Equal(patientId, review.PatientId);
        Assert.Equal(doctorId, review.DoctorId);
        Assert.Equal(5, review.Stars);
        Assert.Equal("Spokojna wizyta i jasne zalecenia.", review.Text);
        Assert.Throws<DomainException>(() => Review.Write(patientId, doctorId, 0, "Za krótko tu.", Now));
    }
}
