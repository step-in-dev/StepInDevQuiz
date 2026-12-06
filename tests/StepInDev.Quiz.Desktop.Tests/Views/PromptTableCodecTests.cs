using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class PromptTableCodecTests
{
    private static readonly string[] DefaultHeaders = ["Столбец 1", "Столбец 2"];
    private static readonly string[] HeadersAB = ["A", "B"];
    private static readonly string[] Row12 = ["1", "2"];
    private static readonly string[] UnescapedHeaders = ["a | b", "`x \\| y`"];

    [Test]
    public void CreateDefault_HasLabelledHeadersAndEmptyBody()
    {
        var table = PromptTableCodec.CreateDefault();

        Assert.That(table.Headers, Is.EqualTo(DefaultHeaders));
        Assert.That(table.Rows, Has.Count.EqualTo(2));
        Assert.That(table.Rows.SelectMany(static row => row), Is.All.Empty);
        Assert.That(table.HasRowHeaders, Is.False);
    }

    [Test]
    public void CreateDefault_WithRowHeaders_LeavesTopLeftCellEmpty()
    {
        var table = PromptTableCodec.CreateDefault(columns: 3, bodyRows: 1, hasRowHeaders: true);

        Assert.That(table.Headers, Is.EqualTo(new[] { string.Empty, "Столбец 2", "Столбец 3" }));
        Assert.That(table.HasRowHeaders, Is.True);
        Assert.That(PromptTableCodec.Serialize(table), Is.EqualTo("|  | Столбец 2 | Столбец 3 |\n| --- | --- | --- |\n|  |  |  |"));
    }

    [Test]
    public void Serialize_WritesAlignmentMarkers()
    {
        var table = new EditableMarkdownTable(
            [QuizDocxTableAlignment.Left, QuizDocxTableAlignment.Center, QuizDocxTableAlignment.Right],
            ["a", "b", "c"],
            [["1", "2", "3"]]);

        Assert.That(PromptTableCodec.Serialize(table), Is.EqualTo("| a | b | c |\n| --- | :---: | ---: |\n| 1 | 2 | 3 |"));
    }

    [Test]
    public void Serialize_EscapesPipesOutsideInlineCodeAndFlattensNewlines()
    {
        var table = new EditableMarkdownTable(
            [QuizDocxTableAlignment.Left, QuizDocxTableAlignment.Left],
            ["A | B", "`x | y`"],
            [["line1\nline2", "a\r\nb"]]);

        Assert.That(
            PromptTableCodec.Serialize(table),
            Is.EqualTo("| A \\| B | `x | y` |\n| --- | --- |\n| line1 line2 | a b |"));
    }

    [Test]
    public void TryFindTableAtCaret_DetectsTableFromHeaderSeparatorAndBody()
    {
        const string source = "Дано:\n| A | B |\n| --- | ---: |\n| 1 | 2 |\nНайдите сумму.";
        var start = source.IndexOf("| A", StringComparison.Ordinal);
        var end = source.IndexOf("\nНайдите", StringComparison.Ordinal);

        foreach (var caret in new[] { start, start + 3, source.IndexOf("---:", StringComparison.Ordinal), end })
        {
            var located = PromptTableCodec.TryFindTableAtCaret(source, caret);

            Assert.That(located, Is.Not.Null, $"caret {caret}");
            Assert.That(located!.StartOffset, Is.EqualTo(start));
            Assert.That(located.EndOffset, Is.EqualTo(end));
            Assert.That(located.Table.Headers, Is.EqualTo(HeadersAB));
            Assert.That(located.Table.Alignments, Is.EqualTo(new[] { QuizDocxTableAlignment.Left, QuizDocxTableAlignment.Right }));
            Assert.That(located.Table.Rows.Single(), Is.EqualTo(Row12));
        }
    }

    [Test]
    public void TryFindTableAtCaret_InProse_ReturnsNull()
    {
        const string source = "Дано:\n| A | B |\n| --- | --- |\n| 1 | 2 |\nНайдите сумму.";

        Assert.That(PromptTableCodec.TryFindTableAtCaret(source, 2), Is.Null);
        Assert.That(PromptTableCodec.TryFindTableAtCaret(source, source.Length), Is.Null);
    }

    [Test]
    public void TryFindTableAtCaret_InsideFencedCode_ReturnsNull()
    {
        const string source = "```\n| A | B |\n| --- | --- |\n| 1 | 2 |\n```";

        Assert.That(PromptTableCodec.TryFindTableAtCaret(source, 6), Is.Null);
    }

    [Test]
    public void TryFindTableAtCaret_CrLfOffsets_PointAtOriginalText()
    {
        const string source = "Дано:\r\n| A | B |\r\n| --- | --- |\r\n| 1 | 2 |\r\nКонец";
        var start = source.IndexOf("| A", StringComparison.Ordinal);
        var end = source.IndexOf("\r\nКонец", StringComparison.Ordinal);

        var located = PromptTableCodec.TryFindTableAtCaret(source, start + 1);

        Assert.That(located, Is.Not.Null);
        Assert.That(located!.StartOffset, Is.EqualTo(start));
        Assert.That(located.EndOffset, Is.EqualTo(end));
    }

    [Test]
    public void TryFindTableAtCaret_UnescapesPipesButKeepsInlineCode()
    {
        const string source = "| a \\| b | `x \\| y` |\n| --- | --- |\n|  | 2 |";

        var located = PromptTableCodec.TryFindTableAtCaret(source, 0);

        Assert.That(located!.Table.Headers, Is.EqualTo(UnescapedHeaders));
        Assert.That(located.Table.Rows.Single(), Is.EqualTo(new[] { string.Empty, "2" }));
    }

    [Test]
    public void AreEqual_SameContentInDifferentInstances_IsTrue()
    {
        Assert.That(PromptTableCodec.AreEqual(PromptTableCodec.CreateDefault(), PromptTableCodec.CreateDefault()), Is.True);
        Assert.That(PromptTableCodec.AreEqual(null, null), Is.True);
    }

    [Test]
    public void AreEqual_WhitespaceTheMarkdownTrims_IsTrue()
    {
        var original = PromptTableCodec.CreateDefault();
        var padded = original with { Headers = ["Столбец 1 ", "Столбец 2"], Rows = [["  ", string.Empty], [string.Empty, string.Empty]] };

        Assert.That(PromptTableCodec.AreEqual(original, padded), Is.True);
    }

    [Test]
    public void AreEqual_AnyStructuralDifference_IsFalse()
    {
        var original = PromptTableCodec.CreateDefault();
        var differentHeader = original with { Headers = ["Имя", "Столбец 2"] };
        var differentCell = original with { Rows = [["1", string.Empty], [string.Empty, string.Empty]] };
        var differentAlignment = original with { Alignments = [QuizDocxTableAlignment.Left, QuizDocxTableAlignment.Right] };
        var extraRow = PromptTableCodec.CreateDefault(bodyRows: 3);
        var extraColumn = PromptTableCodec.CreateDefault(columns: 3);

        foreach (var changed in new[] { differentHeader, differentCell, differentAlignment, extraRow, extraColumn })
        {
            Assert.That(PromptTableCodec.AreEqual(original, changed), Is.False);
        }

        Assert.That(PromptTableCodec.AreEqual(original, null), Is.False);
    }

    [Test]
    public void TryFindTableAtCaret_ParseEditSerialize_PreservesSurroundingText()
    {
        const string source = "Дано:\n|  | Пн | Вт |\n| --- | :---: | ---: |\n| Петя | 1 | 2 |\nНайдите сумму.";
        var located = PromptTableCodec.TryFindTableAtCaret(source, source.IndexOf("Петя", StringComparison.Ordinal))!;
        Assert.That(located.Table.HasRowHeaders, Is.True);
        var edited = located.Table with
        {
            Rows = [.. located.Table.Rows, ["Вася", "3", "4"]],
        };

        var result = PromptFormatting.ReplaceRangeWithBlock(
            source,
            located.StartOffset,
            located.EndOffset,
            PromptTableCodec.Serialize(edited));

        Assert.That(
            result.Text,
            Is.EqualTo("Дано:\n|  | Пн | Вт |\n| --- | :---: | ---: |\n| Петя | 1 | 2 |\n| Вася | 3 | 4 |\nНайдите сумму."));
    }
}
