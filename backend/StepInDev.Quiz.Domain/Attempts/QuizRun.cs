namespace StepInDev.Quiz.Domain.Attempts;

/// <summary>
/// One classroom run («проведение») of a quiz: a teacher-side grouping of attempts
/// (e.g. one class/subgroup sitting at the computers). Students never see runs.
/// Exactly one run per quiz is active at a time; new attempts land in the active run.
/// </summary>
public sealed class QuizRun
{
    public const int NameMaxLength = 80;

    private QuizRun()
    {
    }

    public Guid Id { get; private set; }

    public Guid QuizId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsActive { get; private set; }

    public static QuizRun Create(
        Guid quizId,
        string? name,
        DateTimeOffset createdAt,
        bool isActive = true,
        Guid? id = null)
    {
        if (quizId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор теста.", nameof(quizId));
        }

        return new QuizRun
        {
            Id = id is Guid existing && existing != Guid.Empty ? existing : Guid.NewGuid(),
            QuizId = quizId,
            Name = NormalizeName(name),
            CreatedAt = createdAt,
            IsActive = isActive
        };
    }

    public void Rename(string? name)
    {
        Name = NormalizeName(name);
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }

    public static string NormalizeName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length > NameMaxLength
            ? trimmed[..NameMaxLength]
            : trimmed;
    }
}
