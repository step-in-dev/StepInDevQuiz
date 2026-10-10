namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class QuizFolder
{
    private QuizFolder()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static QuizFolder Create(string name, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        var now = timeProvider.GetUtcNow();
        return new QuizFolder
        {
            Id = Guid.NewGuid(),
            Name = RequireName(name),
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Rename(string name, DateTimeOffset now)
    {
        Name = RequireName(name);
        UpdatedAt = now;
    }

    public static string RequireName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new InvalidQuizException("Нужно название папки.");
        }

        return trimmed;
    }
}
