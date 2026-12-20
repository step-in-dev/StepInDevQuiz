namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingTextNotFoundException : Exception
{
    public TypingTextNotFoundException()
    {
    }

    public TypingTextNotFoundException(string message)
        : base(message)
    {
    }

    public TypingTextNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public TypingTextNotFoundException(Guid textId)
        : base($"Текст «{textId}» не найден.")
    {
        TextId = textId;
    }

    private TypingTextNotFoundException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public static TypingTextNotFoundException ForCode(string code) =>
        new(code, $"Текст с кодом «{code}» не найден.");

    public Guid TextId { get; }

    public string? Code { get; }
}

public sealed class TypingFolderNotFoundException : Exception
{
    public TypingFolderNotFoundException()
    {
    }

    public TypingFolderNotFoundException(string message)
        : base(message)
    {
    }

    public TypingFolderNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public TypingFolderNotFoundException(Guid folderId)
        : base($"Папка «{folderId}» не найдена.")
    {
        FolderId = folderId;
    }

    public Guid FolderId { get; }
}

public sealed class TypingTextNotReadyException : Exception
{
    public TypingTextNotReadyException()
        : this("Текст ещё не готов к прохождению.", [])
    {
    }

    public TypingTextNotReadyException(string message, IReadOnlyList<string> issues)
        : base(message)
    {
        Issues = issues;
    }

    public IReadOnlyList<string> Issues { get; }
}
