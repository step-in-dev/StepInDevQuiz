namespace StepInDev.Quiz.Domain.Attempts;

public sealed class QuizAttempt
{
    public const int MaxFocusLossCount = 10_000;

    private QuizAttempt()
    {
    }

    public Guid Id { get; private set; }

    public Guid QuizId { get; private set; }

    public Guid RunId { get; private set; }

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

    public string? ClientHostName { get; private set; }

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

    public void SaveProgress(QuizAttemptProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);

        if (Status != QuizAttemptStatus.Opened)
        {
            throw new InvalidOperationException("Попытка уже отправлена.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(progress.AnswersJson);
        ArgumentException.ThrowIfNullOrWhiteSpace(progress.GradeJson);
        ArgumentException.ThrowIfNullOrWhiteSpace(progress.QuizSnapshotJson);

        if (progress.Correct < 0 || progress.Total < 0 || progress.Correct > progress.Total)
        {
            throw new ArgumentOutOfRangeException(
                nameof(progress),
                "Correct and Total must be non-negative and Correct <= Total.");
        }

        if (progress.FocusLossCount is < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(progress),
                "FocusLossCount cannot be negative.");
        }

        if (progress.QuestionCount is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(progress),
                "QuestionCount must be positive.");
        }

        if (progress.CurrentQuestion is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(progress),
                "CurrentQuestion must be positive.");
        }

        Correct = progress.Correct;
        Total = progress.Total;
        FocusLossCount = progress.FocusLossCount is int value
            ? Math.Min(value, MaxFocusLossCount)
            : null;
        AnswersJson = progress.AnswersJson;
        GradeJson = progress.GradeJson;
        QuizSnapshotJson = progress.QuizSnapshotJson;
        ProgressUpdatedAt = progress.Timestamp;
        if (!string.IsNullOrWhiteSpace(progress.ClientIpAddress))
        {
            var nextIp = progress.ClientIpAddress.Trim();
            if (!string.Equals(ClientIpAddress, nextIp, StringComparison.Ordinal))
            {
                ClientIpAddress = nextIp;
                ClientHostName = null;
            }
        }

        if (progress.QuestionCount is int nextCount)
        {
            QuestionCount = nextCount;
        }

        if (progress.CurrentQuestion is int nextCurrent)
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

    public void Submit(QuizAttemptProgress progress)
    {
        SaveProgress(progress);

        Status = QuizAttemptStatus.Submitted;
        SubmittedAt = progress.Timestamp;
        var nextIp = string.IsNullOrWhiteSpace(progress.ClientIpAddress)
            ? null
            : progress.ClientIpAddress.Trim();
        if (!string.Equals(ClientIpAddress, nextIp, StringComparison.Ordinal))
        {
            ClientIpAddress = nextIp;
            ClientHostName = null;
        }
    }

    public void SetClientHostName(string? hostName)
    {
        ClientHostName = string.IsNullOrWhiteSpace(hostName)
            ? null
            : hostName.Trim();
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

    public void AssignRun(Guid runId)
    {
        if (runId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор группы.", nameof(runId));
        }

        RunId = runId;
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
