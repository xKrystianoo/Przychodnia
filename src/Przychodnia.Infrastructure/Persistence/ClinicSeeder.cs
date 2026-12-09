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

        var zone = ClinicTime.Zone;
        var hash = passwords.Hash(Password);
        var reception = UserAccount.Create("recepcja@demo.pl", hash, "Maria Wiśniewska", UserRole.Reception);
        var janUser = UserAccount.Create("jan@demo.pl", hash, "Jan Kowalski", UserRole.Patient);
        var ewaUser = UserAccount.Create("ewa@demo.pl", hash, "Ewa Nowak", UserRole.Patient);
        var doctorUsers = Seeds.Select(seed => UserAccount.Create(seed.Email, hash, seed.FullName, UserRole.Doctor)).ToList();
        db.Users.Add(reception);
        db.Users.Add(janUser);
        db.Users.Add(ewaUser);
        db.Users.AddRange(doctorUsers);

        var jan = Patient.Create(janUser.Id);
        var ewa = Patient.Create(ewaUser.Id);
        db.Patients.AddRange(jan, ewa);

        var doctors = Seeds.Zip(doctorUsers, (seed, user) =>
        {
            user.SetAvatar(PortraitFor(seed.Email));
            return Doctor.Create(
                user.Id,
                seed.Specialization,
                seed.Title,
                seed.City,
                seed.ClinicName,
                seed.Street,
                seed.Bio,
                seed.Price);
        }).ToList();
        db.Doctors.AddRange(doctors);

        List<TimeSlot>? annaSlots = null;
        List<WorkingHours>? annaHours = null;
        for (var index = 0; index < Seeds.Count; index++)
        {
            var seed = Seeds[index];
            var hours = WeekdayHours(doctors[index].Id, seed.From, seed.To);
            var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
            var slots = BuildSlots(doctors[index].Id, hours, today, today.AddDays(10), zone);
            db.WorkingHours.AddRange(hours);
            db.TimeSlots.AddRange(slots);
            if (index == 0)
            {
                annaHours = hours;
                annaSlots = slots;
            }
        }

        var anna = doctors[0];
        var sampleSlot = annaSlots!
            .Where(slot => slot.StartsAt > DateTime.UtcNow.AddHours(2))
            .OrderBy(slot => slot.StartsAt)
            .First();
        db.Appointments.Add(Appointment.Schedule(ewa.Id, sampleSlot, DateTime.UtcNow));

        var pastSlot = PastMorningSlot(anna.Id, annaHours!, zone);
        db.TimeSlots.Add(pastSlot);
        db.Appointments.Add(Appointment.ImportCompleted(
            ewa.Id,
            pastSlot,
            "Nadciśnienie tętnicze, kontrola",
            "Pomiar ciśnienia rano i wieczorem. Ograniczyć sól. Wizyta kontrolna za trzy miesiące.",
            pastSlot.EndsAt.AddMinutes(20)));

        await db.SaveChangesAsync(cancellationToken);
    }

    public static async Task EnsureHorizonAsync(ClinicDbContext db, CancellationToken cancellationToken = default)
    {
        var zone = ClinicTime.Zone;
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
        var until = today.AddDays(366);
        var doctorIds = await db.Doctors.Select(doctor => doctor.Id).ToListAsync(cancellationToken);
        var hours = await db.WorkingHours.ToListAsync(cancellationToken);
        var added = false;
        foreach (var doctorId in doctorIds)
        {
            var own = hours.Where(hour => hour.DoctorId == doctorId).ToList();
            if (own.Count == 0)
            {
                continue;
            }

            var existing = await db.TimeSlots
                .Where(slot => slot.DoctorId == doctorId && slot.StartsAt >= DateTime.UtcNow.AddDays(-2))
                .Select(slot => slot.StartsAt)
                .ToListAsync(cancellationToken);
            var taken = existing.Select(MinuteKey).ToHashSet();
            foreach (var slot in BuildSlots(doctorId, own, today, until, zone))
            {
                if (!taken.Add(MinuteKey(slot.StartsAt)))
                {
                    continue;
                }

                db.TimeSlots.Add(slot);
                added = true;
            }
        }

        if (added)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task EnsureCatalogAsync(ClinicDbContext db, CancellationToken cancellationToken = default)
    {
        var rows = await (
            from doctor in db.Doctors
            join user in db.Users on doctor.UserId equals user.Id
            select new { doctor, user }).ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            if (Prices.TryGetValue(row.user.Email, out var price))
            {
                row.doctor.SetVisitPrice(price);
            }

            if (string.IsNullOrWhiteSpace(row.user.AvatarData))
            {
                row.user.SetAvatar(PortraitFor(row.user.Email));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public static string PortraitFor(string email)
    {
        var name = email.Split('@')[0];
        return $"/doctors/{name}.svg";
    }

    public static string MinuteKey(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.ToString("yyyy-MM-dd HH:mm");
    }

    public static List<TimeSlot> BuildSlots(Guid doctorId, IReadOnlyList<WorkingHours> hours, DateTime fromDate, DateTime untilDate, TimeZoneInfo zone)
    {
        var slots = new List<TimeSlot>();
        for (var date = fromDate.Date; date < untilDate.Date; date = date.AddDays(1))
        {
            foreach (var hour in hours.Where(item => item.DoctorId == doctorId && item.Day == date.DayOfWeek))
            {
                for (var cursor = hour.Start; cursor.AddMinutes(30) <= hour.End; cursor = cursor.AddMinutes(30))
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
        }

        return slots;
    }

    private static List<WorkingHours> WeekdayHours(Guid doctorId, TimeOnly start, TimeOnly end)
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        return days.Select(day => WorkingHours.Create(doctorId, day, start, end)).ToList();
    }

    private static TimeSlot PastMorningSlot(Guid doctorId, IReadOnlyList<WorkingHours> hours, TimeZoneInfo zone)
    {
        var date = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date.AddDays(-8);
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            date = date.AddDays(-1);
        }

        var localStart = DateTime.SpecifyKind(date.AddHours(9), DateTimeKind.Unspecified);
        return TimeSlot.Open(
            doctorId,
            TimeZoneInfo.ConvertTimeToUtc(localStart, zone),
            TimeZoneInfo.ConvertTimeToUtc(localStart.AddMinutes(30), zone),
            hours,
            zone);
    }

    private static IReadOnlyList<DoctorSeed> Seeds { get; } =
    [
        new("anna@demo.pl", "Anna Lewandowska", "lek.", "Kardiologia", "Warszawa", "Przychodnia Śródmieście", "ul. Marszałkowska 84",
            "Przyjmuje dorosłych z nadciśnieniem, kołataniem serca i bólem w klatce. Wizyta obejmuje wywiad, pomiar ciśnienia i plan kontroli.",
            new TimeOnly(8, 0), new TimeOnly(12, 0), 200m),
        new("piotr@demo.pl", "Piotr Mazur", "lek.", "Medycyna rodzinna", "Warszawa", "Przychodnia Śródmieście", "ul. Marszałkowska 84",
            "Lekarz pierwszego kontaktu. Zajmuje się infekcjami, badaniami okresowymi i prowadzeniem chorób przewlekłych.",
            new TimeOnly(12, 0), new TimeOnly(16, 0), 150m),
        new("katarzyna@demo.pl", "Katarzyna Wójcik", "dr n. med.", "Dermatologia", "Kraków", "Przychodnia Kazimierz", "ul. Dietla 22",
            "Konsultuje zmiany skórne, trądzik i znamiona. Na wizytę warto zabrać listę kosmetyków i wcześniejsze wyniki.",
            new TimeOnly(9, 0), new TimeOnly(13, 0), 250m),
        new("tomasz@demo.pl", "Tomasz Zieliński", "lek.", "Ortopedia", "Warszawa", "Przychodnia Śródmieście", "ul. Marszałkowska 84",
            "Pomaga przy bólu stawów, urazach sportowych i dolegliwościach kręgosłupa. Ocenia, czy potrzebne jest badanie obrazowe.",
            new TimeOnly(10, 0), new TimeOnly(15, 0), 220m),
        new("magdalena@demo.pl", "Magdalena Kamińska", "lek.", "Pediatria", "Gdańsk", "Przychodnia Wrzeszcz", "al. Grunwaldzka 136",
            "Przyjmuje niemowlęta, dzieci i nastolatków. Rodzic zostaje na wizycie, a kalendarz jest krótszy rano, gdy przychodzi najwięcej maluchów.",
            new TimeOnly(8, 0), new TimeOnly(13, 0), 180m),
        new("adam@demo.pl", "Adam Nowicki", "dr n. med.", "Neurologia", "Wrocław", "Przychodnia Stare Miasto", "ul. Świdnicka 10",
            "Konsultuje bóle głowy, zawroty i zaburzenia czucia. Przed wizytą warto spisać, od kiedy trwają objawy.",
            new TimeOnly(11, 0), new TimeOnly(16, 0), 260m),
        new("joanna@demo.pl", "Joanna Lis", "lek.", "Laryngologia", "Poznań", "Przychodnia Jeżyce", "ul. Dąbrowskiego 45",
            "Zajmuje się uchem, nosem i gardłem: infekcjami, chrypką i niedosłuchem. Bada pacjenta na miejscu.",
            new TimeOnly(8, 0), new TimeOnly(12, 0), 190m),
        new("marek@demo.pl", "Marek Adamski", "dr n. med.", "Ginekologia", "Warszawa", "Przychodnia Śródmieście", "ul. Marszałkowska 84",
            "Prowadzi wizyty kontrolne, antykoncepcję i diagnostykę dolegliwości. Przyjmuje po południu, od poniedziałku do piątku.",
            new TimeOnly(14, 0), new TimeOnly(18, 0), 240m)
    ];

    private static readonly Dictionary<string, decimal> Prices = Seeds.ToDictionary(seed => seed.Email, seed => seed.Price);

    private sealed record DoctorSeed(
        string Email,
        string FullName,
        string Title,
        string Specialization,
        string City,
        string ClinicName,
        string Street,
        string Bio,
        TimeOnly From,
        TimeOnly To,
        decimal Price);
}
