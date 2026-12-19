namespace StepInDev.Quiz.Application.Llm;

public sealed record LlmRequestLogMessage(string Role, string Body);

public sealed record LlmTurnUsage
{
    public int InputTokens { get; init; }

    public int OutputTokens { get; init; }

    public int TotalTokens { get; init; }

    public int? CachedInputTokens { get; init; }

    public int? UncachedInputTokens { get; init; }

    public int? ReasoningTokens { get; init; }

    public int? ReasoningChars { get; init; }

    public string? FinishReason { get; init; }

    public long? DurationMs { get; init; }
}

public interface ILlmRequestLogSession : IDisposable
{
    void RecordTurn(
        int turn,
        bool jsonObject,
        bool toolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> messages,
        string? response = null,
        LlmTurnUsage? usage = null,
        LlmReasoningEffort? reasoningEffort = null);
}

public interface ILlmRequestLog
{
    string FilePath { get; }

    ILlmRequestLogSession StartSession(
        string model,
        string baseUrl,
        IReadOnlyList<string> toolNames,
        string? label = null);
}

public sealed class NullLlmRequestLog : ILlmRequestLog
{
    public static NullLlmRequestLog Instance { get; } = new();

    public string FilePath => string.Empty;

    public ILlmRequestLogSession StartSession(
        string model,
        string baseUrl,
        IReadOnlyList<string> toolNames,
        string? label = null) =>
        NullLlmRequestLogSession.Instance;
}

internal sealed class NullLlmRequestLogSession : ILlmRequestLogSession
{
    public static NullLlmRequestLogSession Instance { get; } = new();

    public void RecordTurn(
        int turn,
        bool jsonObject,
        bool toolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> messages,
        string? response = null,
        LlmTurnUsage? usage = null,
        LlmReasoningEffort? reasoningEffort = null)
    {
    }

    public void Dispose()
    {
    }
}
