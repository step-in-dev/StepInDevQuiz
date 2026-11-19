namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordNotFoundException : Exception
{
    public CrosswordNotFoundException()
    {
    }

    public CrosswordNotFoundException(string message)
        : base(message)
    {
    }

    public CrosswordNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public CrosswordNotFoundException(Guid crosswordId)
        : base($"Кроссворд «{crosswordId}» не найден.")
    {
        CrosswordId = crosswordId;
    }

    public Guid CrosswordId { get; }
}
