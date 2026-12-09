namespace StepInDev.Quiz.Domain.Attempts;

public sealed class QuizAttempt
{
    public const int MaxFocusLossCount = 10_000;

    private QuizAttempt()
    {
    }

    public Guid Id { get; private set; }

    public Guid QuizId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public QuizAttemptStatus Status { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? ProgressUpdatedAt { get; private set; }

    public int? Correct { get; private set; }

    public int? Total { get; private set; }

    public int? FocusLossCount { get; private set; }

    public int? CurrentQuestion { get; private set; }

    public int? QuestionCount { get; private set; }

    public string? ClientIpAddress { get; private set; }

    public string? AnswersJson { get; private set; }

    public string? GradeJson { get; private set; }

    public string? QuizSnapshotJson { get; private set; }

    public static QuizAttempt Open(
        Guid quizId,
        string fullName,
        DateTimeOffset openedAt,
        Guid? id = null,
        string? clientIpAddress = null,
        int? currentQuestion = null,
        int? questionCount = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        EnsureQuestionProgressRange(currentQuestion, questionCount);

        return new QuizAttempt
        {
            Id = id is Guid existing && existing != Guid.Empty ? existing : Guid.NewGuid(),
            QuizId = quizId,
            FullName = fullName.Trim(),
            Status = QuizAttemptStatus.Opened,
            OpenedAt = openedAt,
            ClientIpAddress = string.IsNullOrWhiteSpace(clientIpAddress)
                ? null
                : clientIpAddress.Trim(),
            CurrentQuestion = currentQuestion,
            QuestionCount = questionCount
        };
    }

    public void SaveProgress(
        int correct,
        int total,
        string answersJson,
        string gradeJson,
        string quizSnapshotJson,
        DateTimeOffset progressUpdatedAt,
        int? focusLossCount = null,
        string? clientIpAddress = null,
        int? currentQuestion = null,
        int? questionCount = null)
    {
        if (Status != QuizAttemptStatus.Opened)
        {
            throw new InvalidOperationException("Попытка уже отправлена.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(answersJson);
        ArgumentException.ThrowIfNullOrWhiteSpace(gradeJson);
        ArgumentException.ThrowIfNullOrWhiteSpace(quizSnapshotJson);

        if (correct < 0 || total < 0 || correct > total)
        {
            throw new ArgumentOutOfRangeException(nameof(correct));
        }

        if (focusLossCount is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(focusLossCount));
        }

        if (questionCount is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(questionCount));
        }

        if (currentQuestion is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(currentQuestion));
        }

        Correct = correct;
        Total = total;
        FocusLossCount = focusLossCount is int value
            ? Math.Min(value, MaxFocusLossCount)
            : null;
        AnswersJson = answersJson;
        GradeJson = gradeJson;
        QuizSnapshotJson = quizSnapshotJson;
        ProgressUpdatedAt = progressUpdatedAt;
        if (!string.IsNullOrWhiteSpace(clientIpAddress))
        {
            ClientIpAddress = clientIpAddress.Trim();
        }

        if (questionCount is int nextCount)
        {
            QuestionCount = nextCount;
        }

        if (currentQuestion is int nextCurrent)
        {
            CurrentQuestion = QuestionCount is int max
                ? Math.Min(nextCurrent, max)
                : nextCurrent;
        }
        else if (CurrentQuestion is int existing && QuestionCount is int max && existing > max)
        {
            CurrentQuestion = max;
        }
    }

    public void Submit(
        int correct,
        int total,
        string answersJson,
        string gradeJson,
        string quizSnapshotJson,
        DateTimeOffset submittedAt,
        int? focusLossCount = null,
        string? clientIpAddress = null,
        int? currentQuestion = null,
        int? questionCount = null)
    {
        SaveProgress(
            correct,
            total,
            answersJson,
            gradeJson,
            quizSnapshotJson,
            submittedAt,
            focusLossCount,
            clientIpAddress,
            currentQuestion,
            questionCount);

        Status = QuizAttemptStatus.Submitted;
        SubmittedAt = submittedAt;
        ClientIpAddress = string.IsNullOrWhiteSpace(clientIpAddress)
            ? null
            : clientIpAddress.Trim();
    }

    public void ApplyRegrade(int correct, int total, string gradeJson)
    {
        if (Status != QuizAttemptStatus.Submitted)
        {
            throw new InvalidOperationException("Пересчитать можно только завершённую попытку.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(gradeJson);
        if (correct < 0 || total < 0 || correct > total)
        {
            throw new ArgumentOutOfRangeException(nameof(correct));
        }

        Correct = correct;
        Total = total;
        GradeJson = gradeJson;
    }

    public void Rename(string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        FullName = fullName.Trim();
    }

    private static void EnsureQuestionProgressRange(int? currentQuestion, int? questionCount)
    {
        if (questionCount is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(questionCount));
        }

        if (currentQuestion is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(currentQuestion));
        }

        if (currentQuestion is int cur && questionCount is int count && cur > count)
        {
            throw new ArgumentOutOfRangeException(nameof(currentQuestion));
        }
    }
}
