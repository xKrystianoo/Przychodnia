using Microsoft.EntityFrameworkCore;
using Przychodnia.Application;
using Przychodnia.Domain;

namespace Przychodnia.Infrastructure.Persistence;

public static class ClinicSeeder
{
    public const string Password = "demo123";

    public static async Task SeedAsync(ClinicDbContext db, IPasswordHasher passwords, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById("Central European Standard Time");
        var reception = UserAccount.Create("recepcja@demo.pl", passwords.Hash(Password), "Maria Wiśniewska", UserRole.Reception);
        var annaUser = UserAccount.Create("anna@demo.pl", passwords.Hash(Password), "Anna Lewandowska", UserRole.Doctor);
        var piotrUser = UserAccount.Create("piotr@demo.pl", passwords.Hash(Password), "Piotr Mazur", UserRole.Doctor);
        var janUser = UserAccount.Create("jan@demo.pl", passwords.Hash(Password), "Jan Kowalski", UserRole.Patient);
        var ewaUser = UserAccount.Create("ewa@demo.pl", passwords.Hash(Password), "Ewa Nowak", UserRole.Patient);
        db.Users.AddRange(reception, annaUser, piotrUser, janUser, ewaUser);

        var jan = Patient.Create(janUser.Id);
        var ewa = Patient.Create(ewaUser.Id);
        db.Patients.AddRange(jan, ewa);

        var anna = Doctor.Create(annaUser.Id, "Kardiologia");
        var piotr = Doctor.Create(piotrUser.Id, "Medycyna rodzinna");
        db.Doctors.AddRange(anna, piotr);

        var annaHours = WeekdayHours(anna.Id, new TimeOnly(8, 0), new TimeOnly(12, 0));
        var piotrHours = WeekdayHours(piotr.Id, new TimeOnly(12, 0), new TimeOnly(16, 0));
        db.WorkingHours.AddRange(annaHours);
        db.WorkingHours.AddRange(piotrHours);

        var annaSlots = BuildSlots(anna.Id, annaHours, new TimeOnly(8, 0), new TimeOnly(12, 0), zone);
        var piotrSlots = BuildSlots(piotr.Id, piotrHours, new TimeOnly(12, 0), new TimeOnly(16, 0), zone);
        db.TimeSlots.AddRange(annaSlots);
        db.TimeSlots.AddRange(piotrSlots);

        var sampleSlot = annaSlots
            .Where(slot => slot.StartsAt > DateTime.UtcNow.AddHours(2))
            .OrderBy(slot => slot.StartsAt)
            .First();
        db.Appointments.Add(Appointment.Schedule(ewa.Id, sampleSlot, DateTime.UtcNow));

        await db.SaveChangesAsync(cancellationToken);
    }

    private static List<WorkingHours> WeekdayHours(Guid doctorId, TimeOnly start, TimeOnly end)
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        return days.Select(day => WorkingHours.Create(doctorId, day, start, end)).ToList();
    }

    private static List<TimeSlot> BuildSlots(Guid doctorId, IReadOnlyList<WorkingHours> hours, TimeOnly from, TimeOnly to, TimeZoneInfo zone)
    {
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
        var slots = new List<TimeSlot>();
        for (var offset = 0; offset < 8; offset++)
        {
            var date = today.AddDays(offset);
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            for (var cursor = from; cursor.AddMinutes(30) <= to; cursor = cursor.AddMinutes(30))
            {
                var localStart = DateTime.SpecifyKind(date.Add(cursor.ToTimeSpan()), DateTimeKind.Unspecified);
                var localEnd = localStart.AddMinutes(30);
                slots.Add(TimeSlot.Open(
                    doctorId,
                    TimeZoneInfo.ConvertTimeToUtc(localStart, zone),
                    TimeZoneInfo.ConvertTimeToUtc(localEnd, zone),
                    hours,
                    zone));
            }
        }

        return slots;
    }
}
