using OpenAI.Chat;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Llm;

internal static class OpenAiChatOptionsFactory
{
    public static ChatCompletionOptions Create(
        bool includeReasoningEffort,
        bool jsonObject,
        ILlmToolSession? tools,
        LlmReasoningEffort reasoningEffort)
    {
        var options = new ChatCompletionOptions
        {
            MaxOutputTokenCount = 16384,
            Temperature = 0.2f
        };

        if (tools is not null)
        {
            foreach (var tool in tools.Tools)
            {
                options.Tools.Add(ChatTool.CreateFunctionTool(
                    tool.Name,
                    tool.Description,
                    BinaryData.FromString(tool.ParametersJsonSchema)));
            }
        }

        if (includeReasoningEffort)
        {
#pragma warning disable OPENAI001
            options.ReasoningEffortLevel = ToReasoningEffortLevel(reasoningEffort);
#pragma warning restore OPENAI001
        }

        if (jsonObject)
        {
            options.ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat();
        }

        return options;
    }

#pragma warning disable OPENAI001
    private static ChatReasoningEffortLevel ToReasoningEffortLevel(LlmReasoningEffort reasoningEffort) =>
        reasoningEffort switch
        {
            LlmReasoningEffort.Low => ChatReasoningEffortLevel.Low,
            LlmReasoningEffort.Medium => ChatReasoningEffortLevel.Medium,
            _ => ChatReasoningEffortLevel.None
        };
#pragma warning restore OPENAI001
}
