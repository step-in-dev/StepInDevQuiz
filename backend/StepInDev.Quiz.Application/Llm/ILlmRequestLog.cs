namespace StepInDev.Quiz.Application.Llm;

public sealed record LlmRequestLogMessage(string Role, string Body);

public interface ILlmRequestLog
{
    string FilePath { get; }

    void BeginSession(string model, string baseUrl, IReadOnlyList<string> toolNames);

    void RecordTurn(
        int turn,
        bool jsonObject,
        bool toolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> messages,
        string? response = null);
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
        string? response = null)
    {
    }
}
