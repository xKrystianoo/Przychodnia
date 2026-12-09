namespace Przychodnia.Domain;

public sealed class SavedDoctor
{
    private SavedDoctor()
    {
    }

    public Guid PatientId { get; private set; }
    public Guid DoctorId { get; private set; }

    public static SavedDoctor Create(Guid patientId, Guid doctorId)
    {
        if (patientId == Guid.Empty || doctorId == Guid.Empty)
        {
            throw new DomainException("Zapis wymaga pacjenta i lekarza.");
        }

        return new SavedDoctor
        {
            PatientId = patientId,
            DoctorId = doctorId
        };
    }
}
