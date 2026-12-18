using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.QuizDocxTestHelpers;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDocxOrderIndentationTests
{
    private static readonly string[] PythonCanonicalCode = ["i = 1", "while i <= n:", "print(i)", "i = i + 1"];

    private static readonly string[] PascalCanonicalCode = ["s := 0;", "for var i := 1 to n do", "s := s + i;"];

    [Test]
    public void Build_OrderIndentedCodeSteps_EmitsCodeIndentAfterLetterLabel()
    {
        var document = new QuizDocxDocumentBuilder(new Random(42)).Build(PythonAndPascalQuiz());

        var pythonLines = document.Questions[0].OptionLines;
        Assert.That(pythonLines, Has.Count.EqualTo(4));

        // Top-level step: label + inline-code pill, no indent segment.
        var topLevel = LineWithCode(pythonLines, "i = 1");
        Assert.That(
            topLevel.Segments.Select(segment => segment.Kind),
            Is.EqualTo(new[]
            {
                QuizDocxSegmentKind.Text, QuizDocxSegmentKind.InlineCode
            }));
        Assert.That(topLevel.Segments[0].Text, Does.Match("^[А-Я]\\. $"));
        Assert.That(topLevel.Segments[1].Text, Is.EqualTo("i = 1"));

        // Spaces before the backtick: indent run sits between label and pill.
        var indented = LineWithCode(pythonLines, "print(i)");
        Assert.That(
            indented.Segments.Select(segment => segment.Kind),
            Is.EqualTo(new[]
            {
                QuizDocxSegmentKind.Text,
                QuizDocxSegmentKind.CodeIndent,
                QuizDocxSegmentKind.InlineCode
            }));
        Assert.That(indented.Segments[1].Text, Is.EqualTo("    "));
        Assert.That(indented.Segments[2].Text, Is.EqualTo("print(i)"));

        // Spaces inside the backticks are folded out of the pill as well.
        var insideForm = LineWithCode(pythonLines, "i = i + 1");
        Assert.That(
            insideForm.Segments.Select(segment => segment.Kind),
            Is.EqualTo(new[]
            {
                QuizDocxSegmentKind.Text,
                QuizDocxSegmentKind.CodeIndent,
                QuizDocxSegmentKind.InlineCode
            }));
        Assert.That(insideForm.Segments[1].Text, Is.EqualTo("    "));
        Assert.That(insideForm.Segments[2].Text, Is.EqualTo("i = i + 1"));

        // Pascal: two leading spaces per nesting level.
        var pascalIndented = LineWithCode(document.Questions[1].OptionLines, "s := s + i;");
        Assert.That(
            pascalIndented.Segments.Select(segment => segment.Kind),
            Is.EqualTo(new[]
            {
                QuizDocxSegmentKind.Text,
                QuizDocxSegmentKind.CodeIndent,
                QuizDocxSegmentKind.InlineCode
            }));
        Assert.That(pascalIndented.Segments[1].Text, Is.EqualTo("  "));
        Assert.That(pascalIndented.Segments[2].Text, Is.EqualTo("s := s + i;"));
    }

    [Test]
    public void Build_OrderAnswerKey_MatchesShuffledLetterSequence()
    {
        var document = new QuizDocxDocumentBuilder(new Random(42)).Build(PythonAndPascalQuiz());

        Assert.That(
            QuizDocxPlainText.Flatten(document.Answers[0].Segments),
            Is.EqualTo(AnswerForCanonical(document.Questions[0], PythonCanonicalCode)));
        Assert.That(
            QuizDocxPlainText.Flatten(document.Answers[1].Segments),
            Is.EqualTo(AnswerForCanonical(document.Questions[1], PascalCanonicalCode)));
    }

    [Test]
    public void Build_OrderExtremeIndentation_IsClampedToSixteenSpaces()
    {
        var quiz = CreateQuiz(
            "Отступы",
            Question.Create(
                Guid.NewGuid(),
                "Порядок строк",
                QuestionType.Order,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`a := 1;`", false),
                    Choice.Create(Guid.NewGuid(), "                    `b := 2;`", false),
                    Choice.Create(Guid.NewGuid(), "`c := 3;`", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var line = LineWithCode(document.Questions[0].OptionLines, "b := 2;");

        var indent = line.Segments.Single(segment => segment.Kind == QuizDocxSegmentKind.CodeIndent);
        Assert.That(indent.Text, Is.EqualTo(new string(' ', 16)));
    }

    [Test]
    public void Build_OrderPlainIndentedStep_EmitsCodeIndentBeforeTextSegment()
    {
        var quiz = CreateQuiz(
            "Отступы",
            Question.Create(
                Guid.NewGuid(),
                "Порядок строк",
                QuestionType.Order,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`s := 0;`", false),
                    Choice.Create(Guid.NewGuid(), "  s := s + 1;", false),
                    Choice.Create(Guid.NewGuid(), "`WriteLn(s);`", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var line = document.Questions[0].OptionLines.Single(optionLine =>
            optionLine.Segments.Any(segment => segment.Text == "s := s + 1;"));

        Assert.That(
            line.Segments.Select(segment => segment.Kind),
            Is.EqualTo(new[]
            {
                QuizDocxSegmentKind.Text,
                QuizDocxSegmentKind.CodeIndent,
                QuizDocxSegmentKind.Text
            }));
        Assert.That(line.Segments[1].Text, Is.EqualTo("  "));
        Assert.That(line.Segments[2].Text, Is.EqualTo("s := s + 1;"));
    }

    [Test]
    public void Write_CodeIndentRun_IsMonospaceWithoutShadingOrBorder()
    {
        var document = new QuizDocxDocumentBuilder(new Random(42)).Build(PythonAndPascalQuiz());
        var bytes = QuizDocxWriter.Write(document);

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var paragraph = word.MainDocumentPart!.Document!.Body!.Elements<Paragraph>()
            .Single(p => p.Elements<Run>().Any(run => run.InnerText == "print(i)"));
        var runs = paragraph.Elements<Run>().ToList();

        var indentRun = runs.Single(run => run.InnerText == "    ");
        var indentProperties = indentRun.RunProperties!;
        Assert.That(
            indentProperties.GetFirstChild<RunFonts>()?.Ascii?.Value,
            Is.EqualTo("Courier New"));
        Assert.That(indentProperties.GetFirstChild<NoProof>(), Is.Not.Null);
        Assert.That(indentProperties.GetFirstChild<Shading>(), Is.Null);
        Assert.That(indentProperties.GetFirstChild<Border>(), Is.Null);
        Assert.That(indentRun.OuterXml, Does.Contain("xml:space=\"preserve\""));

        var codeRun = runs.Single(run => run.InnerText == "print(i)");
        var codeProperties = codeRun.RunProperties!;
        Assert.That(
            codeProperties.GetFirstChild<RunFonts>()?.Ascii?.Value,
            Is.EqualTo("Courier New"));
        Assert.That(codeProperties.GetFirstChild<NoProof>(), Is.Not.Null);
        Assert.That(codeProperties.GetFirstChild<Shading>(), Is.Null);
        Assert.That(codeProperties.GetFirstChild<Border>(), Is.Null);
        Assert.That(codeRun.InnerText, Is.EqualTo("print(i)"));
    }

    [Test]
    public void Write_OrderProseStepWithInlineCode_KeepsShadingAndBorder()
    {
        var quiz = CreateQuiz(
            "Порядок",
            Question.Create(
                Guid.NewGuid(),
                "Порядок шагов",
                QuestionType.Order,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "Начать", false),
                    Choice.Create(Guid.NewGuid(), "  Вызвать `print(i)`", false),
                    Choice.Create(Guid.NewGuid(), "Закончить", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var bytes = QuizDocxWriter.Write(document);

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var codeRun = word.MainDocumentPart!.Document!.Body!.Descendants<Run>()
            .Single(run => run.InnerText == "print(i)");
        var properties = codeRun.RunProperties!;
        Assert.That(properties.GetFirstChild<Shading>(), Is.Not.Null);
        Assert.That(properties.GetFirstChild<Border>(), Is.Not.Null);
    }

    private static QuizAggregate PythonAndPascalQuiz() =>
        CreateQuiz(
            "Циклы",
            Question.Create(
                Guid.NewGuid(),
                "Расставь строки Python по порядку.",
                QuestionType.Order,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`i = 1`", false),
                    Choice.Create(Guid.NewGuid(), "`while i <= n:`", false),
                    Choice.Create(Guid.NewGuid(), "    `print(i)`", false),
                    Choice.Create(Guid.NewGuid(), "`    i = i + 1`", false)
                ]),
            Question.Create(
                Guid.NewGuid(),
                "Расставь строки Pascal по порядку.",
                QuestionType.Order,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`s := 0;`", false),
                    Choice.Create(Guid.NewGuid(), "`for var i := 1 to n do`", false),
                    Choice.Create(Guid.NewGuid(), "  `s := s + i;`", false)
                ]));

    private static QuizDocxLine LineWithCode(IReadOnlyList<QuizDocxLine> lines, string code) =>
        lines.Single(line => line.Segments.Any(
            segment => segment.Kind == QuizDocxSegmentKind.InlineCode && segment.Text == code));

    private static string AnswerForCanonical(QuizDocxQuestionBlock question, string[] canonicalCode)
    {
        var letterByCode = question.OptionLines.ToDictionary(
            line => line.Segments.Single(segment => segment.Kind == QuizDocxSegmentKind.InlineCode).Text,
            line => line.Segments[0].Text[0].ToString());
        return string.Join(", ", canonicalCode.Select(code => letterByCode[code]));
    }
}
