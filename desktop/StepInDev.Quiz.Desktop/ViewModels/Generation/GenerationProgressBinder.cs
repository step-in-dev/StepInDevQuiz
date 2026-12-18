using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class GenerationProgressBinder
{
    public static void Apply(
        LlmToolActivity activity,
        Action<string> setModelActivity,
        Action<string> setToolCall)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(setModelActivity);
        ArgumentNullException.ThrowIfNull(setToolCall);

        if (activity.IsStatus)
        {
            setModelActivity(activity.DisplayText);
            if (!LlmGenerationStatuses.KeepsLastToolCallVisible(activity.Detail))
            {
                setToolCall(string.Empty);
            }

            return;
        }

        setToolCall(activity.DisplayText);
    }
}
