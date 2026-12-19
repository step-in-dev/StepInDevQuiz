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

public interface ILlmRequestLog
{
    string FilePath { get; }

    void BeginSession(string model, string baseUrl, IReadOnlyList<string> toolNames);

    void RecordTurn(
        int turn,
        bool jsonObject,
        bool toolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> messages,
        string? response = null,
        LlmTurnUsage? usage = null,
        LlmReasoningEffort? reasoningEffort = null);
}

public sealed class NullLlmRequestLog : ILlmRequestLog
{
    public static NullLlmRequestLog Instance { get; } = new();

    public string FilePath => string.Empty;

    public void BeginSession(string model, string baseUrl, IReadOnlyList<string> toolNames)
    {
    }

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
}
