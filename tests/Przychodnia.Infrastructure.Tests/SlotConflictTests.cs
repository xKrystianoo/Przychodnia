using Microsoft.EntityFrameworkCore;
using Npgsql;
using Przychodnia.Application;
using Przychodnia.Domain;
using Przychodnia.Infrastructure.Persistence;
using Przychodnia.Infrastructure.Security;

namespace Przychodnia.Infrastructure.Tests;

public class SlotConflictTests
{
    private const string AdminConnection = "Host=localhost;Port=5432;Database=postgres;Username=przychodnia;Password=przychodnia";
    private const string TestConnection = "Host=localhost;Port=5432;Database=przychodnia_it;Username=przychodnia;Password=przychodnia";

    [FactOrSkip]
    public async Task Dwie_rownolegle_rezerwacje_jednego_slotu_koncza_sie_jednym_sukcesem()
    {
        await EnsureDatabase();
        var options = new DbContextOptionsBuilder<ClinicDbContext>().UseNpgsql(TestConnection).Options;
        await using (var db = new ClinicDbContext(options))
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
            await Seed(db);
        }

        Guid slotId;
        Guid patientA;
        Guid patientB;
        await using (var db = new ClinicDbContext(options))
        {
            slotId = await db.TimeSlots.Select(slot => slot.Id).SingleAsync();
            var patients = await db.Patients.Select(patient => patient.Id).ToListAsync();
            patientA = patients[0];
            patientB = patients[1];
        }

        var barrier = new Barrier(2);
        var outcomes = await Task.WhenAll(
            Book(options, patientA, slotId, barrier),
            Book(options, patientB, slotId, barrier));

        Assert.Equal(1, outcomes.Count(outcome => outcome == "ok"));
        Assert.Equal(1, outcomes.Count(outcome => outcome == "conflict"));

        await using var check = new ClinicDbContext(options);
        Assert.True(await check.TimeSlots.SingleAsync() is { IsBooked: true });
        Assert.Equal(1, await check.Appointments.CountAsync());
    }

    private static async Task<string> Book(DbContextOptions<ClinicDbContext> options, Guid patientId, Guid slotId, Barrier barrier)
    {
        await using var db = new ClinicDbContext(options);
        var store = new ClinicStore(db, new PasswordHasherAdapter());
        barrier.SignalAndWait(TimeSpan.FromSeconds(15));
        try
        {
            await store.InTransactionAsync(async context =>
            {
                var slot = await context.LockSlotAsync(slotId, CancellationToken.None)
                    ?? throw new InvalidOperationException("Brak slotu.");
                var created = Appointment.Schedule(patientId, slot, DateTime.UtcNow);
                await context.AddAppointmentAsync(created, CancellationToken.None);
                return created.Id;
            }, CancellationToken.None);
            return "ok";
        }
        catch (SlotAlreadyBookedException)
        {
            return "conflict";
        }
    }

    private static async Task Seed(ClinicDbContext db)
    {
        var zone = ClinicTime.Zone;
        var firstUser = UserAccount.Create("a@it.pl", "x", "Anna Test", UserRole.Patient);
        var secondUser = UserAccount.Create("b@it.pl", "x", "Bartek Test", UserRole.Patient);
        var doctorUser = UserAccount.Create("d@it.pl", "x", "Lekarz Test", UserRole.Doctor);
        db.Users.AddRange(firstUser, secondUser, doctorUser);
        db.Patients.AddRange(Patient.Create(firstUser.Id), Patient.Create(secondUser.Id));
        var doctor = Doctor.Create(doctorUser.Id, "Kardiologia", "lek.", "Warszawa", "Przychodnia", "ul. Test 1", "Opis testowy.", 150m);
        db.Doctors.Add(doctor);
        var hours = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }
            .Select(day => WorkingHours.Create(doctor.Id, day, new TimeOnly(8, 0), new TimeOnly(16, 0)))
            .ToList();
        db.WorkingHours.AddRange(hours);

        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date.AddDays(1);
        while (local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            local = local.AddDays(1);
        }

        var startLocal = DateTime.SpecifyKind(local.AddHours(10), DateTimeKind.Unspecified);
        db.TimeSlots.Add(TimeSlot.Open(
            doctor.Id,
            TimeZoneInfo.ConvertTimeToUtc(startLocal, zone),
            TimeZoneInfo.ConvertTimeToUtc(startLocal.AddMinutes(30), zone),
            hours,
            zone));
        await db.SaveChangesAsync();
    }

    private static async Task EnsureDatabase()
    {
        await using var connection = new NpgsqlConnection(AdminConnection);
        await connection.OpenAsync();
        await using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = 'przychodnia_it'", connection);
        if (await exists.ExecuteScalarAsync() is not null)
        {
            return;
        }

        await using var create = new NpgsqlCommand("CREATE DATABASE przychodnia_it OWNER przychodnia", connection);
        await create.ExecuteNonQueryAsync();
    }
}

public sealed class FactOrSkipAttribute : FactAttribute
{
    public FactOrSkipAttribute()
    {
        if (Environment.GetEnvironmentVariable("CLINIC_IT") != "1")
        {
            Skip = "Ustaw CLINIC_IT=1 przy działającym PostgreSQL.";
        }
    }
}
