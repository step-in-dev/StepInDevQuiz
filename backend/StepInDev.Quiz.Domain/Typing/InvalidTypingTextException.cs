namespace StepInDev.Quiz.Domain.Typing;

public sealed class InvalidTypingTextException : Exception
{
    public InvalidTypingTextException()
    {
    }

    public InvalidTypingTextException(string message)
        : base(message)
    {
    }

    public InvalidTypingTextException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
