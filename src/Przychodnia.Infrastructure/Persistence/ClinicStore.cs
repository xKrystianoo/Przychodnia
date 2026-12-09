using Microsoft.EntityFrameworkCore;
using Przychodnia.Application;
using Przychodnia.Domain;

namespace Przychodnia.Infrastructure.Persistence;

public sealed class ClinicStore : IBookingUnitOfWork, IUserDirectory, IClinicQuery, INotificationLog
{
    private readonly ClinicDbContext _db;

    public ClinicStore(ClinicDbContext db)
    {
        _db = db;
    }

    public async Task<T> InTransactionAsync<T>(Func<IBookingContext, Task<T>> action, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var result = await action(new BookingContext(_db));
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public Task<LoginUser?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _db.Users
            .Where(user => user.Email == normalized)
            .Select(user => new LoginUser(user.Id, user.Email, user.PasswordHash, user.FullName, user.Role))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Guid?> PatientIdForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _db.Patients
            .Where(patient => patient.UserId == userId)
            .Select(patient => (Guid?)patient.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Guid?> DoctorIdForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _db.Doctors
            .Where(doctor => doctor.UserId == userId)
            .Select(doctor => (Guid?)doctor.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DoctorListItem>> DoctorsAsync(
        string? search,
        string? specialization,
        string? city,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from doctor in _db.Doctors
            join user in _db.Users on doctor.UserId equals user.Id
            orderby user.FullName
            select new
            {
                doctor.Id,
                user.FullName,
                doctor.Title,
                doctor.Specialization,
                doctor.City,
                doctor.ClinicName,
                doctor.Street,
                doctor.Bio
            }).ToListAsync(cancellationToken);

        var hours = await _db.WorkingHours.ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var nextFree = await _db.TimeSlots
            .Where(slot => !slot.IsBooked && slot.StartsAt > now)
            .GroupBy(slot => slot.DoctorId)
            .Select(group => new { DoctorId = group.Key, At = group.Min(slot => slot.StartsAt) })
            .ToListAsync(cancellationToken);
        var nextMap = nextFree.ToDictionary(item => item.DoctorId, item => item.At);

        var foldedSearch = Fold(search);
        var foldedSpecialization = Fold(specialization);
        var foldedCity = Fold(city);

        return rows
            .Select(row =>
            {
                var own = hours.Where(item => item.DoctorId == row.Id).ToList();
                return new DoctorListItem(
                    row.Id,
                    row.FullName,
                    row.Title,
                    row.Specialization,
                    HoursLabel(own),
                    row.City,
                    row.ClinicName,
                    row.Street,
                    row.Bio,
                    nextMap.TryGetValue(row.Id, out var nextAt) ? nextAt : null);
            })
            .Where(item =>
                (foldedSearch.Length == 0
                    || Fold(item.FullName).Contains(foldedSearch)
                    || Fold(item.Specialization).Contains(foldedSearch)
                    || Fold(item.City).Contains(foldedSearch)
                    || Fold(item.ClinicName).Contains(foldedSearch))
                && (foldedSpecialization.Length == 0 || Fold(item.Specialization) == foldedSpecialization)
                && (foldedCity.Length == 0 || Fold(item.City) == foldedCity))
            .OrderBy(item => item.FullName, StringComparer.Create(new System.Globalization.CultureInfo("pl-PL"), true))
            .ToList();
    }

    public async Task<IReadOnlyList<CalendarEntry>> CalendarAsync(Guid doctorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var slots = await _db.TimeSlots
            .Where(slot => slot.DoctorId == doctorId && slot.StartsAt >= fromUtc && slot.StartsAt < toUtc)
            .OrderBy(slot => slot.StartsAt)
            .ToListAsync(cancellationToken);
        var appointments = await _db.Appointments
            .Where(appointment => appointment.DoctorId == doctorId && appointment.StartsAt >= fromUtc && appointment.StartsAt < toUtc)
            .ToListAsync(cancellationToken);
        var names = await PatientNames(appointments.Select(appointment => appointment.PatientId), cancellationToken);

        return slots.Select(slot =>
        {
            var appointment = appointments.FirstOrDefault(item => item.SlotId == slot.Id && item.Status != AppointmentStatus.Cancelled);
            return new CalendarEntry(
                slot.Id,
                slot.StartsAt,
                slot.EndsAt,
                slot.IsBooked,
                appointment?.Id,
                appointment?.Status,
                appointment is null ? null : names.GetValueOrDefault(appointment.PatientId));
        }).ToList();
    }

    public Task<IReadOnlyList<AppointmentDetails>> ForPatientAsync(Guid patientId, CancellationToken cancellationToken)
    {
        return Details(query => query.Where(appointment => appointment.PatientId == patientId), cancellationToken);
    }

    public Task<IReadOnlyList<AppointmentDetails>> ForDoctorAsync(Guid doctorId, CancellationToken cancellationToken)
    {
        return Details(query => query.Where(appointment => appointment.DoctorId == doctorId), cancellationToken);
    }

    public Task<IReadOnlyList<AppointmentDetails>> AllAsync(CancellationToken cancellationToken)
    {
        return Details(query => query, cancellationToken);
    }

    public async Task<IReadOnlyList<RecordItem>> HistoryAsync(Guid patientId, CancellationToken cancellationToken)
    {
        return await (
            from appointment in _db.Appointments
            join doctor in _db.Doctors on appointment.DoctorId equals doctor.Id
            join user in _db.Users on doctor.UserId equals user.Id
            where appointment.PatientId == patientId && appointment.Status == AppointmentStatus.Completed
            orderby appointment.StartsAt descending
            select new RecordItem(
                appointment.Id,
                appointment.StartsAt,
                user.FullName,
                doctor.Specialization,
                appointment.Diagnosis ?? "",
                appointment.Recommendations ?? "")).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StoredNotice>> LatestAsync(int take, CancellationToken cancellationToken)
    {
        return await _db.Notifications
            .OrderByDescending(notice => notice.ReceivedAt)
            .Take(take)
            .Select(notice => new StoredNotice(notice.ReceivedAt, notice.Kind, notice.Summary))
            .ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<AppointmentDetails>> Details(
        Func<IQueryable<Appointment>, IQueryable<Appointment>> filter,
        CancellationToken cancellationToken)
    {
        var appointments = await filter(_db.Appointments).OrderBy(appointment => appointment.StartsAt).ToListAsync(cancellationToken);
        var patientNames = await PatientNames(appointments.Select(appointment => appointment.PatientId), cancellationToken);
        var doctorIds = appointments.Select(appointment => appointment.DoctorId).Distinct().ToList();
        var doctors = await (
            from doctor in _db.Doctors
            join user in _db.Users on doctor.UserId equals user.Id
            where doctorIds.Contains(doctor.Id)
            select new { doctor.Id, user.FullName, doctor.Specialization }).ToListAsync(cancellationToken);
        var doctorMap = doctors.ToDictionary(doctor => doctor.Id);

        return appointments.Select(appointment =>
        {
            var doctor = doctorMap[appointment.DoctorId];
            return new AppointmentDetails(
                appointment.Id,
                appointment.PatientId,
                appointment.DoctorId,
                patientNames.GetValueOrDefault(appointment.PatientId) ?? "",
                doctor.FullName,
                doctor.Specialization,
                appointment.StartsAt,
                appointment.EndsAt,
                appointment.Status,
                appointment.Diagnosis,
                appointment.Recommendations);
        }).ToList();
    }

    private async Task<Dictionary<Guid, string>> PatientNames(IEnumerable<Guid> patientIds, CancellationToken cancellationToken)
    {
        var ids = patientIds.Distinct().ToList();
        var rows = await (
            from patient in _db.Patients
            join user in _db.Users on patient.UserId equals user.Id
            where ids.Contains(patient.Id)
            select new { patient.Id, user.FullName }).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => row.FullName);
    }

    private static string HoursLabel(IReadOnlyList<WorkingHours> hours)
    {
        if (hours.Count == 0)
        {
            return "brak grafiku";
        }

        var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var first = hours[0];
        var coversWeek = weekdays.All(day => hours.Any(item => item.Day == day && item.Start == first.Start && item.End == first.End));
        var range = $"{first.Start:HH:mm}–{first.End:HH:mm}";
        return coversWeek ? $"pn–pt {range}" : range;
    }

    private static string Fold(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        return value.Trim().ToLowerInvariant()
            .Replace("ą", "a")
            .Replace("ć", "c")
            .Replace("ę", "e")
            .Replace("ł", "l")
            .Replace("ń", "n")
            .Replace("ó", "o")
            .Replace("ś", "s")
            .Replace("ź", "z")
            .Replace("ż", "z");
    }

    private sealed class BookingContext : IBookingContext
    {
        private readonly ClinicDbContext _db;

        public BookingContext(ClinicDbContext db)
        {
            _db = db;
        }

        public async Task<TimeSlot?> LockSlotAsync(Guid slotId, CancellationToken cancellationToken)
        {
            // Ta sama transakcja blokuje wiersz. Drugie żądanie czeka i potem widzi zajęty slot.
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT \"Id\" FROM time_slots WHERE \"Id\" = {slotId} FOR UPDATE",
                cancellationToken);
            return await _db.TimeSlots.FirstOrDefaultAsync(slot => slot.Id == slotId, cancellationToken);
        }

        public async Task<Appointment?> LockAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT \"Id\" FROM appointments WHERE \"Id\" = {appointmentId} FOR UPDATE",
                cancellationToken);
            return await _db.Appointments.FirstOrDefaultAsync(appointment => appointment.Id == appointmentId, cancellationToken);
        }

        public Task<bool> PatientExistsAsync(Guid patientId, CancellationToken cancellationToken)
        {
            return _db.Patients.AnyAsync(patient => patient.Id == patientId, cancellationToken);
        }

        public Task AddAppointmentAsync(Appointment appointment, CancellationToken cancellationToken)
        {
            return _db.Appointments.AddAsync(appointment, cancellationToken).AsTask();
        }
    }
}
