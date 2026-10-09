using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class LlmToolActivityTests
{
    [Test]
    public void SummarizeArguments_UsesGrepPatternAndReadFilePath()
    {
        Assert.That(
            LlmToolActivity.SummarizeArguments("grep", """{"pattern":"fraction","path":"notes.md"}"""),
            Is.EqualTo("fraction"));
        Assert.That(
            LlmToolActivity.SummarizeArguments("read_file", """{"path":"notes.md","offset":1}"""),
            Is.EqualTo("notes.md"));
    }

    [Test]
    public void FromCall_IncludesOptionalListFilesPath()
    {
        Assert.That(
            LlmToolActivity.FromCall("list_files", "{}").DisplayText,
            Is.EqualTo("Вызов list_files"));
        Assert.That(
            LlmToolActivity.FromCall("list_files", """{"path":"notes"}""").DisplayText,
            Is.EqualTo("Вызов list_files notes"));
    }
}
