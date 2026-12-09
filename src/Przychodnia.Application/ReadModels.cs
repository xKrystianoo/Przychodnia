using Przychodnia.Domain;

namespace Przychodnia.Application;

public sealed record VisitNotice(Guid AppointmentId, string Kind, string Summary);

public sealed record LoginUser(Guid Id, string Email, string PasswordHash, string FullName, UserRole Role, string? AvatarData);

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
    string? AvatarData,
    decimal VisitPrice,
    double? Rating,
    int ReviewCount,
    bool Saved,
    DateTime? NextFreeAt);

public sealed record CalendarEntry(
    Guid SlotId,
    DateTime StartsAt,
    DateTime EndsAt,
    bool IsBooked,
    bool IsHeld,
    DateTime? HeldUntil,
    bool HeldByMe,
    Guid? AppointmentId,
    AppointmentStatus? Status,
    string? PatientName,
    bool IsClosed,
    string? Note,
    decimal VisitPrice);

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

public sealed record HoursEdit(string Day, string Start, string End);

public sealed record OwnProfile(
    string Email,
    string FullName,
    string Role,
    string? AvatarData,
    string? Phone,
    string? Title,
    string? Specialization,
    string? City,
    string? ClinicName,
    string? Street,
    string? Bio,
    IReadOnlyList<HoursEdit> Hours,
    DateOnly? DateOfBirth);

public sealed record ProfileUpdate(
    string FullName,
    string? Phone,
    string? AvatarData,
    string? Title,
    string? Specialization,
    string? City,
    string? ClinicName,
    string? Street,
    string? Bio,
    string? Email = null,
    string? NewPassword = null,
    DateOnly? DateOfBirth = null,
    string? FirstName = null,
    string? LastName = null);

public sealed record HoldResult(DateTime HeldUntil, DateTime StartsAt, DateTime EndsAt, decimal VisitPrice);

public sealed record ReviewItem(Guid Id, string PatientName, int Stars, string Text, DateTime CreatedAt, bool Mine);

public sealed record SlotEdit(bool Closed, string? Note);
