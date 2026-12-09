using Microsoft.EntityFrameworkCore;
using Przychodnia.Domain;

namespace Przychodnia.Infrastructure.Persistence;

public sealed class ClinicDbContext : DbContext
{
    public ClinicDbContext(DbContextOptions<ClinicDbContext> options) : base(options)
    {
    }

    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<WorkingHours> WorkingHours => Set<WorkingHours>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<NotificationRecord> Notifications => Set<NotificationRecord>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<SavedDoctor> SavedDoctors => Set<SavedDoctor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(200).IsRequired();
            entity.HasIndex(user => user.Email).IsUnique();
            entity.Property(user => user.FullName).HasMaxLength(200).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(user => user.AvatarData).HasColumnType("text");
            entity.Property(user => user.Role).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<Patient>(entity =>
        {
            entity.ToTable("patients");
            entity.HasKey(patient => patient.Id);
            entity.Property(patient => patient.Phone).HasMaxLength(40).IsRequired();
            entity.Property(patient => patient.DateOfBirth).HasColumnType("date");
            entity.HasIndex(patient => patient.UserId).IsUnique();
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(patient => patient.UserId);
        });

        modelBuilder.Entity<Doctor>(entity =>
        {
            entity.ToTable("doctors");
            entity.HasKey(doctor => doctor.Id);
            entity.HasIndex(doctor => doctor.UserId).IsUnique();
            entity.Property(doctor => doctor.Title).HasMaxLength(40).IsRequired();
            entity.Property(doctor => doctor.Specialization).HasMaxLength(120).IsRequired();
            entity.Property(doctor => doctor.City).HasMaxLength(80).IsRequired();
            entity.Property(doctor => doctor.ClinicName).HasMaxLength(160).IsRequired();
            entity.Property(doctor => doctor.Street).HasMaxLength(160).IsRequired();
            entity.Property(doctor => doctor.Bio).HasMaxLength(2000).IsRequired();
            entity.Property(doctor => doctor.VisitPrice).HasPrecision(8, 2);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(doctor => doctor.UserId);
        });

        modelBuilder.Entity<WorkingHours>(entity =>
        {
            entity.ToTable("working_hours");
            entity.HasKey(hours => hours.Id);
            entity.Property(hours => hours.Day).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<Doctor>().WithMany().HasForeignKey(hours => hours.DoctorId);
        });

        modelBuilder.Entity<TimeSlot>(entity =>
        {
            entity.ToTable("time_slots");
            entity.HasKey(slot => slot.Id);
            entity.Property(slot => slot.Note).HasMaxLength(200);
            entity.HasIndex(slot => new { slot.DoctorId, slot.StartsAt }).IsUnique();
            entity.HasOne<Doctor>().WithMany().HasForeignKey(slot => slot.DoctorId);
        });

        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.ToTable("appointments");
            entity.HasKey(appointment => appointment.Id);
            entity.Property(appointment => appointment.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(appointment => appointment.Diagnosis).HasMaxLength(2000);
            entity.Property(appointment => appointment.Recommendations).HasMaxLength(2000);
            entity.HasIndex(appointment => appointment.SlotId);
            entity.HasOne<Patient>().WithMany().HasForeignKey(appointment => appointment.PatientId);
            entity.HasOne<Doctor>().WithMany().HasForeignKey(appointment => appointment.DoctorId);
            entity.HasOne<TimeSlot>().WithMany().HasForeignKey(appointment => appointment.SlotId);
        });

        modelBuilder.Entity<Review>(entity =>
        {
            entity.ToTable("reviews");
            entity.HasKey(review => review.Id);
            entity.Property(review => review.Text).HasMaxLength(1000).IsRequired();
            entity.HasIndex(review => new { review.PatientId, review.DoctorId }).IsUnique();
            entity.HasOne<Patient>().WithMany().HasForeignKey(review => review.PatientId);
            entity.HasOne<Doctor>().WithMany().HasForeignKey(review => review.DoctorId);
        });

        modelBuilder.Entity<SavedDoctor>(entity =>
        {
            entity.ToTable("saved_doctors");
            entity.HasKey(item => new { item.PatientId, item.DoctorId });
            entity.HasOne<Patient>().WithMany().HasForeignKey(item => item.PatientId);
            entity.HasOne<Doctor>().WithMany().HasForeignKey(item => item.DoctorId);
        });

        modelBuilder.Entity<NotificationRecord>(entity =>
        {
            entity.ToTable("notifications");
            entity.HasKey(notice => notice.Id);
            entity.Property(notice => notice.Kind).HasMaxLength(40);
            entity.Property(notice => notice.Summary).HasMaxLength(300);
        });
    }
}

public sealed class NotificationRecord
{
    public Guid Id { get; set; }
    public Guid AppointmentId { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string Kind { get; set; } = "";
    public string Summary { get; set; } = "";
}
