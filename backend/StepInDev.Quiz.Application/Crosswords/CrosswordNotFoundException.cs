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

    private CrosswordNotFoundException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public static CrosswordNotFoundException ForCode(string code)
    {
        return new CrosswordNotFoundException(code, $"Кроссворд с кодом «{code}» не найден.");
    }

    public Guid CrosswordId { get; }

    public string? Code { get; }
}
