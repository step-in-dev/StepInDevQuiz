using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Tests.Support;

internal sealed class CollectingProgress(List<LlmToolActivity> items) : IProgress<LlmToolActivity>
{
    public void Report(LlmToolActivity value) => items.Add(value);
}
