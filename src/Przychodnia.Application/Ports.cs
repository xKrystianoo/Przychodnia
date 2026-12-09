using Przychodnia.Domain;

namespace Przychodnia.Application;

public interface IClinicClock
{
    DateTime UtcNow { get; }
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public interface IBookingContext
{
    Task<TimeSlot?> LockSlotAsync(Guid slotId, CancellationToken cancellationToken);
    Task<Appointment?> LockAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken);
    Task<bool> PatientExistsAsync(Guid patientId, CancellationToken cancellationToken);
    Task<decimal> VisitPriceAsync(Guid doctorId, CancellationToken cancellationToken);
    Task AddAppointmentAsync(Appointment appointment, CancellationToken cancellationToken);
}

public interface IBookingUnitOfWork
{
    Task<T> InTransactionAsync<T>(Func<IBookingContext, Task<T>> action, CancellationToken cancellationToken);
}

public interface IUserDirectory
{
    Task<LoginUser?> FindByEmailAsync(string email, CancellationToken cancellationToken);
    Task<Guid?> PatientIdForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<Guid?> DoctorIdForUserAsync(Guid userId, CancellationToken cancellationToken);
}

public interface IClinicQuery
{
    Task<IReadOnlyList<DoctorListItem>> DoctorsAsync(string? search, string? specialization, string? city, Guid? viewerPatientId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CalendarEntry>> CalendarAsync(Guid doctorId, DateTime fromUtc, DateTime toUtc, Guid? viewerPatientId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AppointmentDetails>> ForPatientAsync(Guid patientId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AppointmentDetails>> ForDoctorAsync(Guid doctorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AppointmentDetails>> AllAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<RecordItem>> HistoryAsync(Guid patientId, CancellationToken cancellationToken);
}

public interface INotificationPublisher
{
    Task PublishAsync(VisitNotice notice, CancellationToken cancellationToken);
}

public interface INotificationLog
{
    Task<IReadOnlyList<StoredNotice>> LatestAsync(int take, CancellationToken cancellationToken);
}

public interface IDoctorFeedback
{
    Task<IReadOnlyList<ReviewItem>> ReviewsAsync(Guid doctorId, Guid? viewerPatientId, CancellationToken cancellationToken);
    Task WriteReviewAsync(Guid patientId, Guid doctorId, int stars, string text, CancellationToken cancellationToken);
    Task<bool> ToggleSavedAsync(Guid patientId, Guid doctorId, CancellationToken cancellationToken);
}

public interface ISlotEditor
{
    Task EditAsync(Guid doctorId, Guid slotId, bool closed, string? note, CancellationToken cancellationToken);
}

public interface IProfileStore
{
    Task<OwnProfile?> GetAsync(Guid userId, CancellationToken cancellationToken);
    Task UpdateAsync(Guid userId, ProfileUpdate update, CancellationToken cancellationToken);
    Task UpdateHoursAsync(Guid userId, IReadOnlyList<HoursEdit> hours, CancellationToken cancellationToken);
}
