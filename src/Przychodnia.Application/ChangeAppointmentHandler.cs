namespace Przychodnia.Application;

public sealed class CancelAppointmentHandler
{
    private readonly IBookingUnitOfWork _unitOfWork;
    private readonly INotificationPublisher _publisher;

    public CancelAppointmentHandler(IBookingUnitOfWork unitOfWork, INotificationPublisher publisher)
    {
        _unitOfWork = unitOfWork;
        _publisher = publisher;
    }

    public async Task Handle(Guid appointmentId, Guid? onlyPatientId, Guid? onlyDoctorId, CancellationToken cancellationToken)
    {
        var appointment = await _unitOfWork.InTransactionAsync(async context =>
        {
            var current = await context.LockAppointmentAsync(appointmentId, cancellationToken)
                ?? throw new NotFoundException("Nie ma takiej wizyty.");
            if (onlyPatientId is Guid patientId && current.PatientId != patientId)
            {
                throw new ForbiddenException("Można anulować tylko własną wizytę.");
            }

            if (onlyDoctorId is Guid doctorId && current.DoctorId != doctorId)
            {
                throw new ForbiddenException("Można anulować tylko wizytę z własnego grafiku.");
            }

            var slot = await context.LockSlotAsync(current.SlotId, cancellationToken)
                ?? throw new NotFoundException("Nie ma terminu powiązanego z wizytą.");
            current.Cancel(slot);
            return current;
        }, cancellationToken);

        await _publisher.PublishAsync(
            new VisitNotice(appointment.Id, "cancelled", BookAppointmentHandler.Describe("Anulowano wizytę", appointment.StartsAt)),
            cancellationToken);
    }
}

public sealed class CompleteAppointmentHandler
{
    private readonly IBookingUnitOfWork _unitOfWork;
    private readonly INotificationPublisher _publisher;
    private readonly IClinicClock _clock;

    public CompleteAppointmentHandler(IBookingUnitOfWork unitOfWork, INotificationPublisher publisher, IClinicClock clock)
    {
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _clock = clock;
    }

    public async Task Handle(Guid appointmentId, Guid doctorId, string diagnosis, string recommendations, CancellationToken cancellationToken)
    {
        var appointment = await _unitOfWork.InTransactionAsync(async context =>
        {
            var current = await context.LockAppointmentAsync(appointmentId, cancellationToken)
                ?? throw new NotFoundException("Nie ma takiej wizyty.");
            if (current.DoctorId != doctorId)
            {
                throw new ForbiddenException("Kartotekę zapisuje lekarz prowadzący wizytę.");
            }

            current.Complete(diagnosis, recommendations, _clock.UtcNow);
            return current;
        }, cancellationToken);

        await _publisher.PublishAsync(
            new VisitNotice(appointment.Id, "completed", BookAppointmentHandler.Describe("Zakończono wizytę", appointment.StartsAt)),
            cancellationToken);
    }
}

public sealed class NoShowAppointmentHandler
{
    private readonly IBookingUnitOfWork _unitOfWork;
    private readonly INotificationPublisher _publisher;

    public NoShowAppointmentHandler(IBookingUnitOfWork unitOfWork, INotificationPublisher publisher)
    {
        _unitOfWork = unitOfWork;
        _publisher = publisher;
    }

    public async Task Handle(Guid appointmentId, Guid? onlyDoctorId, CancellationToken cancellationToken)
    {
        var appointment = await _unitOfWork.InTransactionAsync(async context =>
        {
            var current = await context.LockAppointmentAsync(appointmentId, cancellationToken)
                ?? throw new NotFoundException("Nie ma takiej wizyty.");
            if (onlyDoctorId is Guid doctorId && current.DoctorId != doctorId)
            {
                throw new ForbiddenException("Nieobecność oznacza lekarz prowadzący albo recepcja.");
            }

            current.MarkNoShow();
            return current;
        }, cancellationToken);

        await _publisher.PublishAsync(
            new VisitNotice(appointment.Id, "noshow", BookAppointmentHandler.Describe("Nieobecność pacjenta", appointment.StartsAt)),
            cancellationToken);
    }
}
