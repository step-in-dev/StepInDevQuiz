namespace StepInDev.Quiz.Application.Llm;

public interface ILlmChatClient
{
    Task<string> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        LlmSettings settings,
        ILlmToolSession? tools = null,
        IProgress<LlmToolActivity>? progress = null,
        string? writingStatus = null,
        CancellationToken cancellationToken = default);
}
