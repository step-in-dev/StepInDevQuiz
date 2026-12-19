using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class GeneratedQuizAuditCompletion
{
    public static async Task<string?> CompleteWithRetryAsync(
        ILlmChatClient chatClient,
        string systemPrompt,
        string userPrompt,
        LlmSettings configured,
        CancellationToken cancellationToken,
        string? sessionLabel = null)
    {
        var callOptions = new LlmChatCallOptions(
            ReasoningEffort: LlmReasoningEffort.Medium,
            SessionLabel: sessionLabel);
        try
        {
            var first = await chatClient.CompleteJsonAsync(
                systemPrompt, userPrompt, configured, callOptions, cancellationToken);
            if (!string.IsNullOrWhiteSpace(first))
            {
                return first;
            }
        }
        catch (QuizGenerationException ex) when (ex.IsEmptyResponse)
        {
            // Retry once with the same parameters when the model returns empty content.
        }

        return await chatClient.CompleteJsonAsync(
            systemPrompt, userPrompt, configured, callOptions, cancellationToken);
    }
}
