namespace Przychodnia.Domain;

public class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }
}

public sealed class SlotAlreadyBookedException : DomainException
{
    public SlotAlreadyBookedException() : base("Termin jest już zajęty.")
    {
    }
}
