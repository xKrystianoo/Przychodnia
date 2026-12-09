using Przychodnia.Domain;

namespace Przychodnia.Application;

public sealed class HoldSlotHandler
{
    private readonly IBookingUnitOfWork _unitOfWork;
    private readonly IClinicClock _clock;

    public HoldSlotHandler(IBookingUnitOfWork unitOfWork, IClinicClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public Task<HoldResult> Handle(Guid patientId, Guid slotId, CancellationToken cancellationToken)
    {
        return _unitOfWork.InTransactionAsync(async context =>
        {
            var slot = await context.LockSlotAsync(slotId, cancellationToken)
                ?? throw new NotFoundException("Nie ma takiego terminu.");
            if (!await context.PatientExistsAsync(patientId, cancellationToken))
            {
                throw new ForbiddenException("To konto pacjenta nie jest w bazie. Wyloguj się i zaloguj ponownie.");
            }

            var now = _clock.UtcNow;
            var until = now.Add(TimeSlot.PaymentWindow);
            slot.Hold(patientId, until, now);
            var price = await context.VisitPriceAsync(slot.DoctorId, cancellationToken);
            return new HoldResult(slot.HeldUntil!.Value, slot.StartsAt, slot.EndsAt, price);
        }, cancellationToken);
    }
}

public sealed class ReleaseHoldHandler
{
    private readonly IBookingUnitOfWork _unitOfWork;
    private readonly IClinicClock _clock;

    public ReleaseHoldHandler(IBookingUnitOfWork unitOfWork, IClinicClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public Task Handle(Guid patientId, Guid slotId, CancellationToken cancellationToken)
    {
        return _unitOfWork.InTransactionAsync(async context =>
        {
            var slot = await context.LockSlotAsync(slotId, cancellationToken)
                ?? throw new NotFoundException("Nie ma takiego terminu.");
            slot.ReleaseHold(patientId, _clock.UtcNow);
            return true;
        }, cancellationToken);
    }
}
