namespace StepInDev.Quiz.Domain.Typing;

public sealed class TypingText
{
    private TypingText()
    {
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public TypingLanguage Language { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public Guid? FolderId { get; private set; }

    public TypingMode Mode { get; private set; } = TypingMode.Practice;

    public bool AllowHints { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static TypingText Create(
        string title,
        TypingLanguage language,
        string body,
        Guid? folderId,
        TimeProvider timeProvider,
        string? code = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        EnsureLanguage(language);
        EnsureBodyLength(body);

        var now = timeProvider.GetUtcNow();
        return new TypingText
        {
            Id = Guid.NewGuid(),
            Code = ResolveCode(code),
            Title = NormalizeTitle(title),
            Language = language,
            Body = body ?? string.Empty,
            FolderId = folderId,
            Mode = TypingMode.Practice,
            AllowHints = false,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string title,
        TypingLanguage language,
        string body,
        DateTimeOffset now,
        TypingMode mode = TypingMode.Practice,
        bool allowHints = false)
    {
        EnsureLanguage(language);
        EnsureMode(mode);
        EnsureBodyLength(body);
        Title = NormalizeTitle(title);
        Language = language;
        Body = body ?? string.Empty;
        Mode = mode;
        AllowHints = allowHints;
        UpdatedAt = now;
    }

    public void Rename(string title, DateTimeOffset now)
    {
        Title = NormalizeTitle(title);
        UpdatedAt = now;
    }

    public void SetCode(string code, DateTimeOffset now)
    {
        Code = ResolveCode(code);
        UpdatedAt = now;
    }

    public void MoveToFolder(Guid? folderId, DateTimeOffset now)
    {
        FolderId = folderId;
        UpdatedAt = now;
    }

    public static string DisplayTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        return trimmed.Length == 0 ? "Без названия" : trimmed;
    }

    private static string NormalizeTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length > TypingLimits.MaxTitleLength)
        {
            throw new InvalidTypingTextException("Название текста не должно превышать 120 символов.");
        }

        return trimmed;
    }

    private static void EnsureBodyLength(string? body)
    {
        if ((body?.Length ?? 0) > TypingLimits.MaxBodyLength)
        {
            throw new InvalidTypingTextException("Текст не должен превышать 4000 символов.");
        }
    }

    private static void EnsureLanguage(TypingLanguage language)
    {
        if (!Enum.IsDefined(language))
        {
            throw new InvalidTypingTextException("Некорректный язык текста.");
        }
    }

    private static void EnsureMode(TypingMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new InvalidTypingTextException("Некорректный режим текста.");
        }
    }

    private static string ResolveCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return JoinCode.Generate();
        }

        return JoinCode.TryNormalizeUserCode(code)
            ?? throw new InvalidTypingTextException("Некорректный код текста.");
    }
}
