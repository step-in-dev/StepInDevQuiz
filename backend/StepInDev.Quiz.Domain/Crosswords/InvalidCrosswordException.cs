namespace StepInDev.Quiz.Domain.Crosswords;

public sealed class InvalidCrosswordException : Exception
{
    public InvalidCrosswordException()
    {
    }

    public InvalidCrosswordException(string message)
        : base(message)
    {
    }

    public InvalidCrosswordException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
