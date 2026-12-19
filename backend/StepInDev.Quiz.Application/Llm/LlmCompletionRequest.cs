namespace StepInDev.Quiz.Application.Llm;

internal sealed record LlmCompletionRequest(
    string SystemPrompt,
    string UserPrompt,
    LlmSettings Configured,
    ILlmToolSession? Tools = null,
    IProgress<LlmToolActivity>? ToolProgress = null,
    string? WritingStatus = null,
    LlmReasoningEffort ReasoningEffort = LlmReasoningEffort.Low)
{
    public string? SessionLabel { get; init; }
}
