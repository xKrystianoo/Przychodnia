using Przychodnia.Domain;

namespace Przychodnia.Application;

public sealed record VisitNotice(Guid AppointmentId, string Kind, string Summary);

public sealed record LoginUser(Guid Id, string Email, string PasswordHash, string FullName, UserRole Role);

public sealed record DoctorListItem(
    Guid Id,
    string FullName,
    string Title,
    string Specialization,
    string HoursLabel,
    string City,
    string ClinicName,
    string Street,
    string Bio,
    DateTime? NextFreeAt);

public sealed record CalendarEntry(
    Guid SlotId,
    DateTime StartsAt,
    DateTime EndsAt,
    bool IsBooked,
    Guid? AppointmentId,
    AppointmentStatus? Status,
    string? PatientName);

public sealed record AppointmentDetails(
    Guid Id,
    Guid PatientId,
    Guid DoctorId,
    string PatientName,
    string DoctorName,
    string Specialization,
    DateTime StartsAt,
    DateTime EndsAt,
    AppointmentStatus Status,
    string? Diagnosis,
    string? Recommendations);

public sealed record RecordItem(
    Guid AppointmentId,
    DateTime StartsAt,
    string DoctorName,
    string Specialization,
    string Diagnosis,
    string Recommendations);

public sealed record StoredNotice(DateTime ReceivedAt, string Kind, string Summary);
