using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class GenerationProgressBinderTests
{
    [Test]
    public void Apply_KeepsToolCallVisibleDuringStudyingStatuses()
    {
        var activity = string.Empty;
        var toolCall = string.Empty;

        GenerationProgressBinder.Apply(
            LlmToolActivity.FromCall("read_file", """{"path":"notes.md"}"""),
            text => activity = text,
            text => toolCall = text);
        Assert.That(toolCall, Is.EqualTo("Вызов read_file notes.md"));
        Assert.That(activity, Is.Empty);

        GenerationProgressBinder.Apply(
            LlmToolActivity.Status(LlmGenerationStatuses.StudyingFindings),
            text => activity = text,
            text => toolCall = text);
        Assert.That(activity, Is.EqualTo(LlmGenerationStatuses.StudyingFindings));
        Assert.That(toolCall, Is.EqualTo("Вызов read_file notes.md"));
    }

    [Test]
    public void Apply_ClearsToolCallWhenWritingOrRepairing()
    {
        var activity = string.Empty;
        var toolCall = "Вызов list_files";

        GenerationProgressBinder.Apply(
            LlmToolActivity.Status(LlmGenerationStatuses.WritingQuestions),
            text => activity = text,
            text => toolCall = text);
        Assert.That(activity, Is.EqualTo(LlmGenerationStatuses.WritingQuestions));
        Assert.That(toolCall, Is.Empty);

        toolCall = "Вызов list_files";
        GenerationProgressBinder.Apply(
            LlmToolActivity.Status(LlmGenerationStatuses.Repairing),
            text => activity = text,
            text => toolCall = text);
        Assert.That(activity, Is.EqualTo(LlmGenerationStatuses.Repairing));
        Assert.That(toolCall, Is.Empty);

        toolCall = "Вызов list_files";
        GenerationProgressBinder.Apply(
            LlmToolActivity.Status(LlmGenerationStatuses.CheckingQuestions),
            text => activity = text,
            text => toolCall = text);
        Assert.That(activity, Is.EqualTo(LlmGenerationStatuses.CheckingQuestions));
        Assert.That(toolCall, Is.Empty);
    }
}
