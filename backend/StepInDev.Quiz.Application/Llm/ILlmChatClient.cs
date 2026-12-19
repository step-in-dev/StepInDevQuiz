namespace StepInDev.Quiz.Application.Llm;

public enum LlmReasoningEffort
{
    None = 0,
    Low = 1,
    Medium = 2
}

public sealed record LlmChatCallOptions(
    ILlmToolSession? Tools = null,
    IProgress<LlmToolActivity>? Progress = null,
    string? WritingStatus = null,
    LlmReasoningEffort ReasoningEffort = LlmReasoningEffort.None,
    string? SessionLabel = null);

public interface ILlmChatClient
{
    Task<string> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        LlmSettings settings,
        LlmChatCallOptions? options = null,
        CancellationToken cancellationToken = default);
}
