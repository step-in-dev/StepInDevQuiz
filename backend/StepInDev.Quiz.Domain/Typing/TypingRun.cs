using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Domain.Typing;

/// <summary>
/// One classroom run («группа») of a typing text: a teacher-side grouping of attempts.
/// Students never see runs. Exactly one run per typing text is active at a time.
/// </summary>
public sealed class TypingRun
{
    public const int NameMaxLength = QuizRun.NameMaxLength;

    private TypingRun()
    {
    }

    public Guid Id { get; private set; }

    public Guid TypingTextId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsActive { get; private set; }

    public static TypingRun Create(
        Guid typingTextId,
        string? name,
        DateTimeOffset createdAt,
        bool isActive = true,
        Guid? id = null)
    {
        if (typingTextId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор текста.", nameof(typingTextId));
        }

        return new TypingRun
        {
            Id = id is Guid existing && existing != Guid.Empty ? existing : Guid.NewGuid(),
            TypingTextId = typingTextId,
            Name = QuizRun.NormalizeName(name),
            CreatedAt = createdAt,
            IsActive = isActive
        };
    }

    public void Rename(string? name) => Name = QuizRun.NormalizeName(name);

    public void SetActive(bool isActive) => IsActive = isActive;
}
