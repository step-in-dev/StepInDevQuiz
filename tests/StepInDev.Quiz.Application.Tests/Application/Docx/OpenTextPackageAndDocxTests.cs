using System.IO.Compression;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.QuizDocxTestHelpers;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class OpenTextPackageAndDocxTests
{
    private static readonly string[] TriangleAnswerTexts = ["1.", "  *", " **", "***"];
    private static readonly string[] SingleLineCodeRuns = ["1 2 3", "1, 2, 3"];
    private static readonly string[] OutputWithExtraAnswerTexts = ["1.", "1", "2", "также:", "1", "", "2"];

    [Test]
    public async Task Package_RoundTripsOpenTextRule()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var source = new FakeQuizRepository();
        var quizService = new QuizService(source, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var package = new QuizPackageService(source, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var quizId = await quizService.Create();
        var rule = new OpenTextRule(
            OpenTextMode.Numeric,
            NumericTolerance: 0.01m,
            AdditionalAcceptedAnswers: ["42,0"]);
        await quizService.Save(new QuizContent(
            quizId,
            "Число",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Сколько?",
                    QuestionType.OpenText,
                    "42",
                    [],
                    OpenTextRule: rule)
            ]));

        var bytes = await package.Export([quizId], []);
        var target = new FakeQuizRepository();
        var targetPackage = new QuizPackageService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        await using var stream = new MemoryStream(bytes);
        var document = targetPackage.Read(stream);
        var imported = await targetPackage.Import(document, SelectAll(document));
        var loaded = await new QuizService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time)
            .GetById(imported.QuizIds[0]);

        var loadedRule = loaded.Questions[0].OpenTextRule;
        Assert.That(loadedRule, Is.Not.Null);
        Assert.That(loadedRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(loadedRule.NumericTolerance, Is.EqualTo(0.01m));
        Assert.That(loadedRule.AdditionalAcceptedAnswers, Does.Contain("42,0"));
    }

    [Test]
    public async Task Package_ImportsLegacyDocumentWithoutOpenTextRule()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var json =
            """
            {
              "format": "stepindev.quiz.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00+00:00",
              "folders": [],
              "quizzes": [
                {
                  "title": "Старый",
                  "questions": [
                    {
                      "prompt": "Столица?",
                      "type": "OpenText",
                      "acceptedAnswer": "Париж",
                      "choices": [],
                      "points": 1
                    }
                  ]
                }
              ]
            }
            """;
        var target = new FakeQuizRepository();
        var package = new QuizPackageService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var document = package.Read(new MemoryStream(ZipRawJson(json)));
        var imported = await package.Import(document, SelectAll(document));
        var loaded = await new QuizService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time)
            .GetById(imported.QuizIds[0]);

        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.EqualTo("Париж"));
        Assert.That(loaded.Questions[0].OpenTextRule, Is.Null);
    }

    [Test]
    public void Docx_FormatsSynonymsAndNumericTolerance()
    {
        var quiz = CreateQuiz(
            "Ключ",
            Question.Create(
                Guid.NewGuid(),
                "Число π",
                QuestionType.OpenText,
                "3.14",
                [],
                new QuestionOptions(OpenTextRule: new OpenTextRule(
                    OpenTextMode.Numeric,
                    NumericTolerance: 0.01m,
                    AdditionalAcceptedAnswers: ["3,14"]))));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var answer = QuizDocxPlainText.Flatten(document.Answers[0].Segments);
        Assert.That(answer, Does.Contain("3.14"));
        Assert.That(answer, Does.Contain("±"));
        Assert.That(answer, Does.Contain("3,14"));
        Assert.That(answer, Does.Contain("также"));
    }

    [Test]
    public void Docx_MultiLineProgramOutput_WritesCodeLinesWithoutRawNewlines()
    {
        var answers = AnswerParagraphs(ProgramOutputQuiz("  *\n **\n***"));

        Assert.That(answers.Select(paragraph => paragraph.InnerText), Is.EqualTo(TriangleAnswerTexts));
        foreach (var codeLine in answers.Skip(1))
        {
            Assert.That(codeLine.ParagraphProperties?.Shading?.Fill?.Value, Is.EqualTo("F7F8FA"));
            Assert.That(codeLine.Descendants<RunFonts>().Single().Ascii?.Value, Is.EqualTo("Courier New"));
        }

        var leading = answers[1].Descendants<Text>().Single();
        Assert.That(leading.Space?.Value, Is.EqualTo(SpaceProcessingModeValues.Preserve));
        Assert.That(AllTexts(answers), Has.None.Contains("\n"));
    }

    [Test]
    public void Docx_ProgramOutput_KeepsBackticksLiteral()
    {
        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(ProgramOutputQuiz("`a` and **b**"));

        Assert.That(document.Answers[0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, "`a` and **b**")
        }));
    }

    [Test]
    public void Docx_SingleLineProgramOutput_UsesMonospaceAndListsExtras()
    {
        var quiz = ProgramOutputQuiz("1 2 3", ["1, 2, 3"]);
        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var answers = AnswerParagraphs(quiz);

        Assert.That(QuizDocxPlainText.Flatten(document.Answers[0].Segments), Is.EqualTo("1 2 3 (также: 1, 2, 3)"));
        Assert.That(answers, Has.Count.EqualTo(1));
        Assert.That(answers[0].InnerText, Is.EqualTo("1. 1 2 3 (также: 1, 2, 3)"));
        var codeRuns = answers[0].Elements<Run>()
            .Where(run => run.RunProperties?.RunFonts?.Ascii?.Value == "Courier New")
            .Select(run => run.InnerText);
        Assert.That(codeRuns, Is.EqualTo(SingleLineCodeRuns));
    }

    [Test]
    public void Docx_MultiLineProgramOutputWithExtras_ListsEachOutputBlock()
    {
        var quiz = ProgramOutputQuiz("1\n2", ["1\r\n\r\n2"]);
        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var answers = AnswerParagraphs(quiz);

        Assert.That(QuizDocxPlainText.Flatten(document.Answers[0].Segments), Is.EqualTo("1\n2\nтакже:\n1\n\n2"));
        Assert.That(answers.Select(paragraph => paragraph.InnerText), Is.EqualTo(OutputWithExtraAnswerTexts));
        Assert.That(answers[3].ParagraphProperties?.Shading, Is.Null);
        Assert.That(answers[3].ParagraphProperties?.Indentation?.Left?.Value, Is.EqualTo("240"));
        Assert.That(answers[5].ParagraphProperties?.Shading?.Fill?.Value, Is.EqualTo("F7F8FA"));
        Assert.That(AllTexts(answers), Has.None.Contains("\n"));
    }

    [TestCase("42\n", "1. 42")]
    [TestCase("1\r\n2\r\n\r\n", "2")]
    public void Docx_ProgramOutputTrailingNewlines_AreNotRenderedAsEmptyLines(string output, string lastParagraph)
    {
        var answers = AnswerParagraphs(ProgramOutputQuiz(output));

        Assert.That(answers[^1].InnerText, Is.EqualTo(lastParagraph));
    }

    [Test]
    public void Docx_MultiLineTextAnswer_UsesLineBreaksInsteadOfRawNewlines()
    {
        var quiz = CreateQuiz(
            "Ключ",
            Question.Create(Guid.NewGuid(), "Строки?", QuestionType.OpenText, "первая\nвторая", []));
        var answers = AnswerParagraphs(quiz);

        Assert.That(answers, Has.Count.EqualTo(1));
        Assert.That(answers[0].Descendants<Break>().Count(), Is.EqualTo(1));
        Assert.That(answers[0].InnerText, Is.EqualTo("1. перваявторая"));
        Assert.That(AllTexts(answers), Has.None.Contains("\n"));
    }

    private static QuizAggregate ProgramOutputQuiz(string output, IReadOnlyList<string>? extras = null) =>
        CreateQuiz(
            "Вывод",
            Question.Create(
                Guid.NewGuid(),
                "Что напечатает программа?",
                QuestionType.OpenText,
                output,
                [],
                new QuestionOptions(OpenTextRule: new OpenTextRule(OpenTextMode.ProgramOutput, AdditionalAcceptedAnswers: extras))));

    private static List<Paragraph> AnswerParagraphs(QuizAggregate quiz)
    {
        var bytes = QuizDocxWriter.Write(new QuizDocxDocumentBuilder(new Random(1)).Build(quiz));
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var paragraphs = word.MainDocumentPart!.Document!.Body!.Elements<Paragraph>().ToList();
        var heading = paragraphs.FindIndex(paragraph => paragraph.InnerText == "Ответы");
        return paragraphs.Skip(heading + 1).Select(paragraph => (Paragraph)paragraph.CloneNode(true)).ToList();
    }

    private static List<string> AllTexts(IEnumerable<Paragraph> paragraphs) =>
        paragraphs.SelectMany(paragraph => paragraph.Descendants<Text>()).Select(text => text.Text).ToList();

    private static QuizPackageImportSelection SelectAll(QuizPackageDocument document)
    {
        var quizzes = document.Quizzes ?? [];
        return new QuizPackageImportSelection(Enumerable.Range(0, quizzes.Count).ToList(), []);
    }

    private static byte[] ZipRawJson(string json)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(QuizPackageService.PackageEntryName);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(json);
        }

        return memory.ToArray();
    }
}
