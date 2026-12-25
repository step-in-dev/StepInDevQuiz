namespace StepInDev.Quiz.Domain.Crosswords;

public sealed class Crossword
{
    private Crossword()
    {
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public Guid? FolderId { get; private set; }

    public CrosswordLayout Layout { get; private set; } = CrosswordLayout.FromPlacements(0, 0, []);

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Crossword Create(
        string title,
        Guid? folderId,
        CrosswordLayout layout,
        TimeProvider timeProvider,
        string? code = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (layout.PlacedCount == 0)
        {
            throw new InvalidCrosswordException("Нужно хотя бы одно слово.");
        }

        var now = timeProvider.GetUtcNow();
        return new Crossword
        {
            Id = Guid.NewGuid(),
            Code = ResolveCode(code),
            Title = NormalizeTitle(title),
            FolderId = folderId,
            Layout = layout,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(string title, CrosswordLayout layout, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.PlacedCount == 0)
        {
            throw new InvalidCrosswordException("Нужно хотя бы одно слово.");
        }

        Title = NormalizeTitle(title);
        Layout = layout;
        UpdatedAt = now;
    }

    public void Rename(string title, DateTimeOffset now)
    {
        Title = NormalizeTitle(title);
        UpdatedAt = now;
    }

    public void RegenerateCode(DateTimeOffset now)
    {
        Code = JoinCode.Generate();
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

    private static string NormalizeTitle(string? title) => title?.Trim() ?? string.Empty;

    private static string ResolveCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return JoinCode.Generate();
        }

        return JoinCode.TryNormalizeUserCode(code)
            ?? throw new InvalidCrosswordException("Некорректный код кроссворда.");
    }
}
