using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class LlmToolActivityTests
{
    [Test]
    public void SummarizeArguments_UsesGrepPatternAndReadFileDetails()
    {
        Assert.That(
            LlmToolActivity.SummarizeArguments("grep", """{"pattern":"fraction","path":"notes.md"}"""),
            Is.EqualTo("fraction"));
        Assert.That(
            LlmToolActivity.SummarizeArguments("read_file", """{"path":"notes.md","offset":1}"""),
            Is.EqualTo("notes.md, смещение 1"));
        Assert.That(
            LlmToolActivity.SummarizeArguments(
                "read_file",
                """{"path":"notes.md","offset":12,"limit":40}"""),
            Is.EqualTo("notes.md, смещение 12, 40 строк"));
        Assert.That(
            LlmToolActivity.SummarizeArguments("read_file", """{"path":"notes.md","limit":5}"""),
            Is.EqualTo("notes.md, 5 строк"));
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
        Assert.That(
            LlmToolActivity.FromCall(
                "read_file",
                """{"path":"notes.md","offset":3,"limit":10}""").DisplayText,
            Is.EqualTo("Вызов read_file notes.md, смещение 3, 10 строк"));
    }

    [Test]
    public void Status_DisplayTextIsPlainMessage()
    {
        var status = LlmToolActivity.Status("Просим модель исправить ответ…");
        Assert.That(status.IsStatus, Is.True);
        Assert.That(status.DisplayText, Is.EqualTo("Просим модель исправить ответ…"));
    }
}
