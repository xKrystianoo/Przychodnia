using Przychodnia.Domain;

namespace Przychodnia.Application;

public sealed class BookAppointmentHandler
{
    private readonly IBookingUnitOfWork _unitOfWork;
    private readonly INotificationPublisher _publisher;
    private readonly IClinicClock _clock;

    public BookAppointmentHandler(IBookingUnitOfWork unitOfWork, INotificationPublisher publisher, IClinicClock clock)
    {
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _clock = clock;
    }

    public async Task<Guid> Handle(Guid patientId, Guid slotId, CancellationToken cancellationToken)
    {
        var appointment = await _unitOfWork.InTransactionAsync(async context =>
        {
            var slot = await context.LockSlotAsync(slotId, cancellationToken)
                ?? throw new NotFoundException("Nie ma takiego terminu.");
            if (!await context.PatientExistsAsync(patientId, cancellationToken))
            {
                throw new ForbiddenException("To konto pacjenta nie jest w bazie. Wyloguj się i zaloguj ponownie.");
            }

            var created = Appointment.Schedule(patientId, slot, _clock.UtcNow, requireHold: true);
            await context.AddAppointmentAsync(created, cancellationToken);
            return created;
        }, cancellationToken);

        await _publisher.PublishAsync(
            new VisitNotice(appointment.Id, "booked", ClinicTime.Describe("Nowa rezerwacja", appointment.StartsAt)),
            cancellationToken);

        return appointment.Id;
    }
}
