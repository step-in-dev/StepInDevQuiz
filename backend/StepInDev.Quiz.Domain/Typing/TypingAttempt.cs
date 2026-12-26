using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Domain.Typing;

public sealed record TypingAttemptSubmissionData(
    int ElapsedMs,
    int TotalKeystrokes,
    int CorrectKeystrokes,
    int ErrorCount,
    IReadOnlyList<string>? WeakChars,
    DateTimeOffset Timestamp,
    string? ClientIpAddress = null);

public sealed class TypingAttempt
{
    public const int MaxElapsedMs = 3_600_000;
    public const int MaxWeakCharsCount = 5;
    public const int WeakCharsMaxLength = 32;

    private TypingAttempt()
    {
    }

    public Guid Id { get; private set; }

    public Guid TypingTextId { get; private set; }

    public Guid RunId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public QuizAttemptStatus Status { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? ProgressUpdatedAt { get; private set; }

    public int? TypedChars { get; private set; }

    public int? TotalChars { get; private set; }

    public int? ElapsedMs { get; private set; }

    public int? TotalKeystrokes { get; private set; }

    public int? CorrectKeystrokes { get; private set; }

    public int? ErrorCount { get; private set; }

    public int? Cpm { get; private set; }

    public double? Accuracy { get; private set; }

    public string? WeakChars { get; private set; }

    public string? ClientIpAddress { get; private set; }

    public string? ClientHostName { get; private set; }

    public static TypingAttempt Open(
        Guid typingTextId,
        string fullName,
        DateTimeOffset openedAt,
        int? totalChars = null,
        Guid? id = null,
        string? clientIpAddress = null)
    {
        if (typingTextId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор текста.", nameof(typingTextId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        if (totalChars is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalChars), "TotalChars must be positive.");
        }

        return new TypingAttempt
        {
            Id = id is Guid existing && existing != Guid.Empty ? existing : Guid.NewGuid(),
            TypingTextId = typingTextId,
            FullName = fullName.Trim(),
            Status = QuizAttemptStatus.Opened,
            OpenedAt = openedAt,
            TotalChars = totalChars,
            TypedChars = totalChars.HasValue ? 0 : null,
            ClientIpAddress = string.IsNullOrWhiteSpace(clientIpAddress)
                ? null
                : clientIpAddress.Trim()
        };
    }

    public void SaveProgress(
        int typedChars,
        int totalChars,
        DateTimeOffset timestamp,
        string? clientIpAddress = null)
    {
        if (Status != QuizAttemptStatus.Opened)
        {
            throw new InvalidOperationException("Попытка уже отправлена.");
        }

        if (totalChars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalChars), "TotalChars must be positive.");
        }

        if (typedChars < 0 || typedChars > totalChars)
        {
            throw new ArgumentOutOfRangeException(nameof(typedChars), "TypedChars must be between 0 and TotalChars.");
        }

        TypedChars = typedChars;
        TotalChars = totalChars;
        ProgressUpdatedAt = timestamp;
        ApplyClientIp(clientIpAddress);
    }

    public void Submit(TypingAttemptSubmissionData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (Status != QuizAttemptStatus.Opened)
        {
            throw new InvalidOperationException("Попытка уже отправлена.");
        }

        if (data.ElapsedMs < 0 || data.ElapsedMs > MaxElapsedMs)
        {
            throw new ArgumentOutOfRangeException(nameof(data), "ElapsedMs is out of range.");
        }

        if (data.CorrectKeystrokes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(data), "CorrectKeystrokes cannot be negative.");
        }

        if (data.TotalKeystrokes < data.CorrectKeystrokes)
        {
            throw new ArgumentOutOfRangeException(nameof(data), "TotalKeystrokes must be >= CorrectKeystrokes.");
        }

        if (data.ErrorCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(data), "ErrorCount cannot be negative.");
        }

        ElapsedMs = data.ElapsedMs;
        TotalKeystrokes = data.TotalKeystrokes;
        CorrectKeystrokes = data.CorrectKeystrokes;
        ErrorCount = data.ErrorCount;
        Cpm = ComputeCpm(data.CorrectKeystrokes, data.ElapsedMs);
        Accuracy = ComputeAccuracy(data.CorrectKeystrokes, data.TotalKeystrokes);
        WeakChars = FormatWeakChars(NormalizeWeakChars(data.WeakChars));
        TypedChars = TotalChars ?? data.CorrectKeystrokes;
        Status = QuizAttemptStatus.Submitted;
        SubmittedAt = data.Timestamp;
        ApplyClientIp(data.ClientIpAddress);
    }

    public void SetClientHostName(string? hostName)
    {
        ClientHostName = string.IsNullOrWhiteSpace(hostName)
            ? null
            : hostName.Trim();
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

    public static int ComputeCpm(int correctKeystrokes, int elapsedMs) =>
        elapsedMs < 500
            ? 0
            : (int)Math.Round(correctKeystrokes / (double)elapsedMs * 60_000d, MidpointRounding.AwayFromZero);

    public static double ComputeAccuracy(int correctKeystrokes, int totalKeystrokes) =>
        totalKeystrokes == 0
            ? 100.0
            : Math.Round(correctKeystrokes / (double)totalKeystrokes * 1000d, MidpointRounding.AwayFromZero) / 10.0;

    public static IReadOnlyList<string> NormalizeWeakChars(IReadOnlyList<string>? raw)
    {
        if (raw is null || raw.Count == 0)
        {
            return [];
        }

        var result = new List<string>(MaxWeakCharsCount);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in raw)
        {
            if (result.Count >= MaxWeakCharsCount || string.IsNullOrEmpty(item))
            {
                continue;
            }

            var display = item == " " ? "␣" : item.Trim();
            if (display.Length == 0 || display.Length > 2 || !seen.Add(display))
            {
                continue;
            }

            result.Add(display);
        }

        return result;
    }

    public static string? FormatWeakChars(IReadOnlyList<string> weakChars)
    {
        if (weakChars.Count == 0)
        {
            return null;
        }

        var joined = string.Join(' ', weakChars);
        return joined.Length > WeakCharsMaxLength
            ? joined[..WeakCharsMaxLength].TrimEnd()
            : joined;
    }

    public static IReadOnlyList<string> ParseWeakChars(string? stored) =>
        string.IsNullOrWhiteSpace(stored)
            ? []
            : stored.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private void ApplyClientIp(string? clientIpAddress)
    {
        if (string.IsNullOrWhiteSpace(clientIpAddress))
        {
            return;
        }

        var nextIp = clientIpAddress.Trim();
        if (!string.Equals(ClientIpAddress, nextIp, StringComparison.Ordinal))
        {
            ClientIpAddress = nextIp;
            ClientHostName = null;
        }
    }
}
