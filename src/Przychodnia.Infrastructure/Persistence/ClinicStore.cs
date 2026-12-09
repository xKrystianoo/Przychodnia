using Microsoft.EntityFrameworkCore;
using Przychodnia.Application;
using Przychodnia.Domain;

namespace Przychodnia.Infrastructure.Persistence;

public sealed class ClinicStore : IBookingUnitOfWork, IUserDirectory, IClinicQuery, INotificationLog, IProfileStore, ISlotEditor, IDoctorFeedback
{
    private readonly ClinicDbContext _db;
    private readonly IPasswordHasher _passwords;

    public ClinicStore(ClinicDbContext db, IPasswordHasher passwords)
    {
        _db = db;
        _passwords = passwords;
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
            .Select(user => new LoginUser(user.Id, user.Email, user.PasswordHash, user.FullName, user.Role, user.AvatarData))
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
        Guid? viewerPatientId,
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
                doctor.Bio,
                user.AvatarData,
                doctor.VisitPrice
            }).ToListAsync(cancellationToken);

        var hours = await _db.WorkingHours.ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var nextFree = await _db.TimeSlots
            .Where(slot => !slot.IsBooked && !slot.IsClosed && slot.StartsAt > now && (slot.HeldUntil == null || slot.HeldUntil <= now))
            .GroupBy(slot => slot.DoctorId)
            .Select(group => new { DoctorId = group.Key, At = group.Min(slot => slot.StartsAt) })
            .ToListAsync(cancellationToken);
        var nextMap = nextFree.ToDictionary(item => item.DoctorId, item => item.At);
        var reviewStats = await _db.Reviews
            .GroupBy(review => review.DoctorId)
            .Select(group => new { DoctorId = group.Key, Count = group.Count(), Average = group.Average(review => (double)review.Stars) })
            .ToListAsync(cancellationToken);
        var reviewMap = reviewStats.ToDictionary(item => item.DoctorId);
        var savedIds = viewerPatientId is Guid patientId
            ? await _db.SavedDoctors.Where(item => item.PatientId == patientId).Select(item => item.DoctorId).ToListAsync(cancellationToken)
            : new List<Guid>();
        var savedSet = savedIds.ToHashSet();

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
                    row.AvatarData,
                    row.VisitPrice,
                    reviewMap.TryGetValue(row.Id, out var stat) ? Math.Round(stat.Average, 1) : null,
                    stat?.Count ?? 0,
                    savedSet.Contains(row.Id),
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

    public async Task<IReadOnlyList<CalendarEntry>> CalendarAsync(
        Guid doctorId,
        DateTime fromUtc,
        DateTime toUtc,
        Guid? viewerPatientId,
        CancellationToken cancellationToken)
    {
        var slots = await _db.TimeSlots
            .Where(slot => slot.DoctorId == doctorId && slot.StartsAt >= fromUtc && slot.StartsAt < toUtc)
            .OrderBy(slot => slot.StartsAt)
            .ToListAsync(cancellationToken);
        var appointments = await _db.Appointments
            .Where(appointment => appointment.DoctorId == doctorId && appointment.StartsAt >= fromUtc && appointment.StartsAt < toUtc)
            .ToListAsync(cancellationToken);
        var names = await PatientNames(appointments.Select(appointment => appointment.PatientId), cancellationToken);
        var price = await _db.Doctors
            .Where(doctor => doctor.Id == doctorId)
            .Select(doctor => doctor.VisitPrice)
            .FirstOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return slots.Select(slot =>
        {
            var appointment = appointments.FirstOrDefault(item => item.SlotId == slot.Id && item.Status != AppointmentStatus.Cancelled);
            var held = slot.HasActiveHold(now);
            return new CalendarEntry(
                slot.Id,
                slot.StartsAt,
                slot.EndsAt,
                slot.IsBooked,
                held,
                held ? slot.HeldUntil : null,
                held && viewerPatientId is Guid viewer && viewer == slot.HeldByPatientId,
                appointment?.Id,
                appointment?.Status,
                appointment is null ? null : names.GetValueOrDefault(appointment.PatientId),
                slot.IsClosed,
                slot.Note,
                price);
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

    public async Task<OwnProfile?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _db.Users.FirstOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var patient = await _db.Patients.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        var doctor = await _db.Doctors.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        IReadOnlyList<HoursEdit> hours = doctor is null
            ? Array.Empty<HoursEdit>()
            : await _db.WorkingHours
                .Where(item => item.DoctorId == doctor.Id)
                .OrderBy(item => item.Day)
                .Select(item => new HoursEdit(item.Day.ToString(), item.Start.ToString("HH:mm"), item.End.ToString("HH:mm")))
                .ToListAsync(cancellationToken);

        return new OwnProfile(
            user.Email,
            user.FullName,
            user.Role.ToString(),
            user.AvatarData,
            patient?.Phone,
            doctor?.Title,
            doctor?.Specialization,
            doctor?.City,
            doctor?.ClinicName,
            doctor?.Street,
            doctor?.Bio,
            hours,
            patient?.DateOfBirth);
    }

    public async Task UpdateAsync(Guid userId, ProfileUpdate update, CancellationToken cancellationToken)
    {
        var user = await _db.Users.FirstOrDefaultAsync(item => item.Id == userId, cancellationToken)
            ?? throw new NotFoundException("Nie ma takiego konta.");
        var patient = await _db.Patients.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        if (patient is not null && update.FirstName is not null)
        {
            user.Rename(update.FirstName, update.LastName ?? "");
        }
        else
        {
            user.Rename(update.FullName);
        }

        user.SetAvatar(update.AvatarData);

        if (patient is not null)
        {
            patient.SetPhone(update.Phone);
            patient.SetDateOfBirth(update.DateOfBirth);
            if (string.IsNullOrWhiteSpace(update.Email))
            {
                throw new DomainException("E-mail jest wymagany.");
            }

            var email = update.Email.Trim().ToLowerInvariant();
            var taken = await _db.Users.AnyAsync(other => other.Id != user.Id && other.Email == email, cancellationToken);
            if (taken)
            {
                throw new DomainException("Ten adres e-mail jest już używany.");
            }

            user.ChangeEmail(email);
            if (!string.IsNullOrWhiteSpace(update.NewPassword))
            {
                var password = update.NewPassword.Trim();
                if (password.Length < 6)
                {
                    throw new DomainException("Nowe hasło musi mieć co najmniej 6 znaków.");
                }

                user.ChangePasswordHash(_passwords.Hash(password));
            }
        }

        var doctor = await _db.Doctors.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        doctor?.Update(
            update.Title ?? "",
            update.Specialization ?? "",
            update.City ?? "",
            update.ClinicName ?? "",
            update.Street ?? "",
            update.Bio ?? "");

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateHoursAsync(Guid userId, IReadOnlyList<HoursEdit> hours, CancellationToken cancellationToken)
    {
        var doctor = await _db.Doctors.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            ?? throw new ForbiddenException("Grafik zmienia tylko lekarz.");
        var parsed = hours.Select(item => ParseHour(doctor.Id, item)).ToList();
        if (parsed.Select(item => item.Day).Distinct().Count() != parsed.Count)
        {
            throw new DomainException("Każdy dzień może mieć jeden zakres godzin.");
        }

        var existingHours = await _db.WorkingHours.Where(item => item.DoctorId == doctor.Id).ToListAsync(cancellationToken);
        _db.WorkingHours.RemoveRange(existingHours);
        _db.WorkingHours.AddRange(parsed);

        var now = DateTime.UtcNow;
        var zone = ClinicTime.Zone;
        var future = await _db.TimeSlots.Where(slot => slot.DoctorId == doctor.Id && slot.StartsAt > now).ToListAsync(cancellationToken);
        foreach (var slot in future)
        {
            slot.ReleaseExpiredHold(now);
            if (slot.IsBooked || slot.IsClosed || slot.HasActiveHold(now))
            {
                continue;
            }

            if (!parsed.Any(hour => hour.Covers(slot.StartsAt, slot.EndsAt, zone)))
            {
                _db.TimeSlots.Remove(slot);
            }
        }

        var taken = await _db.TimeSlots
            .Where(slot => slot.DoctorId == doctor.Id)
            .Select(slot => slot.StartsAt)
            .ToListAsync(cancellationToken);
        var keys = taken.Select(ClinicSeeder.MinuteKey).ToHashSet();
        var today = TimeZoneInfo.ConvertTimeFromUtc(now, zone).Date;
        foreach (var slot in ClinicSeeder.BuildSlots(doctor.Id, parsed, today, today.AddDays(366), zone))
        {
            if (keys.Add(ClinicSeeder.MinuteKey(slot.StartsAt)))
            {
                _db.TimeSlots.Add(slot);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReviewItem>> ReviewsAsync(Guid doctorId, Guid? viewerPatientId, CancellationToken cancellationToken)
    {
        var rows = await (
            from review in _db.Reviews
            join patient in _db.Patients on review.PatientId equals patient.Id
            join user in _db.Users on patient.UserId equals user.Id
            where review.DoctorId == doctorId
            orderby review.CreatedAt descending
            select new { review.Id, review.PatientId, user.FullName, review.Stars, review.Text, review.CreatedAt }).ToListAsync(cancellationToken);
        return rows.Select(row => new ReviewItem(
            row.Id,
            row.FullName,
            row.Stars,
            row.Text,
            row.CreatedAt,
            viewerPatientId is Guid viewer && viewer == row.PatientId)).ToList();
    }

    public async Task WriteReviewAsync(Guid patientId, Guid doctorId, int stars, string text, CancellationToken cancellationToken)
    {
        if (!await _db.Doctors.AnyAsync(doctor => doctor.Id == doctorId, cancellationToken))
        {
            throw new NotFoundException("Nie ma takiego lekarza.");
        }

        if (!await _db.Patients.AnyAsync(patient => patient.Id == patientId, cancellationToken))
        {
            throw new ForbiddenException("To konto pacjenta nie jest w bazie. Wyloguj się i zaloguj ponownie.");
        }

        var now = DateTime.UtcNow;
        var existing = await _db.Reviews.FirstOrDefaultAsync(
            review => review.PatientId == patientId && review.DoctorId == doctorId,
            cancellationToken);
        if (existing is null)
        {
            _db.Reviews.Add(Review.Write(patientId, doctorId, stars, text, now));
        }
        else
        {
            existing.Revise(stars, text, now);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> ToggleSavedAsync(Guid patientId, Guid doctorId, CancellationToken cancellationToken)
    {
        if (!await _db.Doctors.AnyAsync(doctor => doctor.Id == doctorId, cancellationToken))
        {
            throw new NotFoundException("Nie ma takiego lekarza.");
        }

        if (!await _db.Patients.AnyAsync(patient => patient.Id == patientId, cancellationToken))
        {
            throw new ForbiddenException("To konto pacjenta nie jest w bazie. Wyloguj się i zaloguj ponownie.");
        }

        var existing = await _db.SavedDoctors.FirstOrDefaultAsync(
            item => item.PatientId == patientId && item.DoctorId == doctorId,
            cancellationToken);
        if (existing is null)
        {
            _db.SavedDoctors.Add(SavedDoctor.Create(patientId, doctorId));
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        _db.SavedDoctors.Remove(existing);
        await _db.SaveChangesAsync(cancellationToken);
        return false;
    }

    public async Task EditAsync(Guid doctorId, Guid slotId, bool closed, string? note, CancellationToken cancellationToken)
    {
        var slot = await _db.TimeSlots.FirstOrDefaultAsync(item => item.Id == slotId && item.DoctorId == doctorId, cancellationToken)
            ?? throw new NotFoundException("Nie ma takiego terminu.");
        var now = DateTime.UtcNow;
        if (closed)
        {
            slot.Close(note, now);
        }
        else
        {
            slot.ReleaseExpiredHold(now);
            slot.Reopen();
            slot.SetNote(note);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static WorkingHours ParseHour(Guid doctorId, HoursEdit edit)
    {
        if (!Enum.TryParse<DayOfWeek>(edit.Day, true, out var day))
        {
            throw new DomainException("Nieznany dzień tygodnia.");
        }

        if (!TimeOnly.TryParse(edit.Start, out var start) || !TimeOnly.TryParse(edit.End, out var end))
        {
            throw new DomainException("Podaj godziny w formacie HH:mm.");
        }

        return WorkingHours.Create(doctorId, day, start, end);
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

        public async Task<decimal> VisitPriceAsync(Guid doctorId, CancellationToken cancellationToken)
        {
            var price = await _db.Doctors
                .Where(doctor => doctor.Id == doctorId)
                .Select(doctor => (decimal?)doctor.VisitPrice)
                .FirstOrDefaultAsync(cancellationToken);
            return price ?? 0;
        }

        public Task AddAppointmentAsync(Appointment appointment, CancellationToken cancellationToken)
        {
            return _db.Appointments.AddAsync(appointment, cancellationToken).AsTask();
        }
    }
}
