using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Przychodnia.Application;
using Przychodnia.Infrastructure.Notifications;
using Przychodnia.Infrastructure.Persistence;
using Przychodnia.Infrastructure.Security;

namespace Przychodnia.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ClinicDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Clinic")));

        services.AddScoped<ClinicStore>();
        services.AddScoped<IBookingUnitOfWork>(provider => provider.GetRequiredService<ClinicStore>());
        services.AddScoped<IUserDirectory>(provider => provider.GetRequiredService<ClinicStore>());
        services.AddScoped<IClinicQuery>(provider => provider.GetRequiredService<ClinicStore>());
        services.AddScoped<INotificationLog>(provider => provider.GetRequiredService<ClinicStore>());
        services.AddScoped<IProfileStore>(provider => provider.GetRequiredService<ClinicStore>());
        services.AddScoped<ISlotEditor>(provider => provider.GetRequiredService<ClinicStore>());
        services.AddScoped<IDoctorFeedback>(provider => provider.GetRequiredService<ClinicStore>());
        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();
        services.AddSingleton<IClinicClock, SystemClinicClock>();
        services.AddSingleton(provider => new RabbitMqNotifications(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<RabbitMqNotifications>>(),
            configuration["Rabbit:Host"] ?? "localhost",
            configuration["Rabbit:User"] ?? "guest",
            configuration["Rabbit:Password"] ?? "guest"));
        services.AddSingleton<INotificationPublisher>(provider => provider.GetRequiredService<RabbitMqNotifications>());
        services.AddHostedService(provider => provider.GetRequiredService<RabbitMqNotifications>());

        services.AddScoped<BookAppointmentHandler>();
        services.AddScoped<HoldSlotHandler>();
        services.AddScoped<ReleaseHoldHandler>();
        services.AddScoped<CancelAppointmentHandler>();
        services.AddScoped<CompleteAppointmentHandler>();
        services.AddScoped<NoShowAppointmentHandler>();
        return services;
    }
}
