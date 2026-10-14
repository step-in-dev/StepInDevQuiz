using System.IO.Compression;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDocxDocumentBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] SingleChoiceLines = ["А. 3", "Б. 4", "В. 5"];
    private static readonly string[] MultipleChoiceLines = ["А. 2", "Б. 3", "В. 4"];
    private static readonly char[] CyrillicAbc = ['А', 'Б', 'В'];
    private static readonly string[] OrderCanonical = ["Первый", "Второй", "Третий"];
    private static readonly string[] MatchingTerms = ["1. термин1", "2. термин2", "3. термин3"];
    private static readonly string[] MatchingCanonicalMeanings = ["значение1", "значение2", "значение3"];
    private static readonly string[] FencedPromptLines =
    [
        "What does this print? Write the number only.",
        "a = 2",
        "print(a + 2)"
    ];

    [Test]
    public void Build_SingleAndMultipleChoice_UsesStoredOrderAndCorrectLetters()
    {
        var quiz = CreateQuiz(
            "Алгебра",
            Question.Create(
                Guid.NewGuid(),
                "2 + 2?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "3", false),
                    Choice.Create(Guid.NewGuid(), "4", true),
                    Choice.Create(Guid.NewGuid(), "5", false)
                ]),
            Question.Create(
                Guid.NewGuid(),
                "Чётные?",
                QuestionType.MultipleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "2", true),
                    Choice.Create(Guid.NewGuid(), "3", false),
                    Choice.Create(Guid.NewGuid(), "4", true)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);

        Assert.That(document.Title, Is.EqualTo("Алгебра"));
        Assert.That(document.Questions[0].OptionLines, Is.EqualTo(SingleChoiceLines));
        Assert.That(document.Answers[0].Text, Is.EqualTo("Б"));
        Assert.That(document.Questions[1].OptionLines, Is.EqualTo(MultipleChoiceLines));
        Assert.That(document.Answers[1].Text, Is.EqualTo("А, В"));
    }

    [Test]
    public void Build_OpenText_AddsBlankBodyAndAcceptedAnswer()
    {
        var quiz = CreateQuiz(
            "География",
            Question.Create(
                Guid.NewGuid(),
                "Столица Франции?",
                QuestionType.OpenText,
                "Париж",
                []));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);

        Assert.That(document.Questions[0].BodyKind, Is.EqualTo(QuizDocxBodyKind.OpenBlank));
        Assert.That(document.Questions[0].OptionLines, Is.Empty);
        Assert.That(document.Answers[0].Text, Is.EqualTo("Париж"));
    }

    [Test]
    public void Build_Order_ShufflesWithoutMutatingQuizAndAnswerIsCorrectLetterSequence()
    {
        var firstId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var secondId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var thirdId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var quiz = CreateQuiz(
            "Слои",
            Question.Create(
                Guid.NewGuid(),
                "Порядок шагов",
                QuestionType.Order,
                string.Empty,
                [
                    Choice.Create(firstId, "Первый", false),
                    Choice.Create(secondId, "Второй", false),
                    Choice.Create(thirdId, "Третий", false)
                ]));

        var originalOrder = quiz.Questions[0].Choices.Select(choice => choice.Id).ToList();
        var document = new QuizDocxDocumentBuilder(new Random(42)).Build(quiz);

        Assert.That(quiz.Questions[0].Choices.Select(choice => choice.Id), Is.EqualTo(originalOrder));
        Assert.That(document.Questions[0].BodyKind, Is.EqualTo(QuizDocxBodyKind.Options));
        Assert.That(document.Questions[0].OptionLines, Has.Count.EqualTo(3));
        Assert.That(document.Questions[0].OptionLines.Select(line => line[0]), Is.EqualTo(CyrillicAbc));

        var displayTexts = document.Questions[0].OptionLines
            .Select(line => line[3..])
            .ToList();
        Assert.That(displayTexts, Is.Not.EqualTo(OrderCanonical));

        var letterByText = document.Questions[0].OptionLines.ToDictionary(
            line => line[3..],
            line => line[0].ToString());
        var expectedAnswer = string.Join(", ", OrderCanonical.Select(text => letterByText[text]));
        Assert.That(document.Answers[0].Text, Is.EqualTo(expectedAnswer));
    }

    [Test]
    public void Build_Matching_UsesNumbersAndShuffledLetters()
    {
        var a = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var b = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var c = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var quiz = CreateQuiz(
            "Биология",
            Question.Create(
                Guid.NewGuid(),
                "Соотнесите",
                QuestionType.Matching,
                string.Empty,
                [
                    Choice.Create(a, "термин1", false, "значение1"),
                    Choice.Create(b, "термин2", false, "значение2"),
                    Choice.Create(c, "термин3", false, "значение3")
                ]));

        var originalMatches = quiz.Questions[0].Choices.Select(choice => (choice.Text, choice.Match)).ToList();
        var document = new QuizDocxDocumentBuilder(new Random(7)).Build(quiz);

        Assert.That(
            quiz.Questions[0].Choices.Select(choice => (choice.Text, choice.Match)),
            Is.EqualTo(originalMatches));
        Assert.That(document.Questions[0].BodyKind, Is.EqualTo(QuizDocxBodyKind.MatchingColumns));
        Assert.That(document.Questions[0].MatchingTerms, Is.EqualTo(MatchingTerms));
        Assert.That(document.Questions[0].MatchingMeanings, Has.Count.EqualTo(3));
        Assert.That(document.Questions[0].MatchingMeanings.Select(line => line[0]), Is.EqualTo(CyrillicAbc));

        var meaningTexts = document.Questions[0].MatchingMeanings.Select(line => line[3..]).ToList();
        Assert.That(meaningTexts, Is.Not.EqualTo(MatchingCanonicalMeanings));

        var letterByMeaning = document.Questions[0].MatchingMeanings.ToDictionary(
            line => line[3..],
            line => line[0].ToString());
        var expected = string.Join(
            ", ",
            MatchingCanonicalMeanings.Select((meaning, index) => $"{index + 1} — {letterByMeaning[meaning]}"));
        Assert.That(document.Answers[0].Text, Is.EqualTo(expected));
    }

    [Test]
    public void Build_EmptyTitle_UsesDefault()
    {
        var quiz = CreateQuiz(string.Empty);
        var document = new QuizDocxDocumentBuilder().Build(quiz);
        Assert.That(document.Title, Is.EqualTo("Тест"));
    }

    [Test]
    public void Build_PromptWithFenceAndBackticks_ProducesPlainLinesWithoutMarkers()
    {
        var originalPrompt = "What does this print? Write the number only.\n```\na = 2\nprint(a + 2)\n```";
        var quiz = CreateQuiz(
            "Код",
            Question.Create(
                Guid.NewGuid(),
                originalPrompt,
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`4`", true),
                    Choice.Create(Guid.NewGuid(), "5", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);

        Assert.That(quiz.Questions[0].Prompt, Is.EqualTo(originalPrompt));
        Assert.That(quiz.Questions[0].Choices[0].Text, Is.EqualTo("`4`"));
        Assert.That(document.Questions[0].PromptLines, Is.EqualTo(FencedPromptLines));
        Assert.That(document.Questions[0].OptionLines[0], Is.EqualTo("А. `4`"));
        Assert.That(string.Join('\n', document.Questions[0].PromptLines), Does.Not.Contain("```"));
    }

    [Test]
    public async Task Export_WritesNonEmptyDocxPackage()
    {
        var repository = new FakeQuizRepository();
        var quiz = CreateQuiz(
            "Экспорт",
            Question.Create(
                Guid.NewGuid(),
                "2 + 2?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "4", true),
                    Choice.Create(Guid.NewGuid(), "5", false)
                ]));
        await repository.Add(quiz);

        var bytes = await new QuizDocxExportService(repository, new QuizDocxDocumentBuilder(new Random(1)))
            .Export(quiz.Id);

        Assert.That(bytes.Length, Is.GreaterThan(0));
        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.That(archive.GetEntry("[Content_Types].xml"), Is.Not.Null);
        Assert.That(archive.Entries.Any(entry => entry.FullName.Contains("document.xml", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    public void Export_MissingQuiz_Throws()
    {
        var service = new QuizDocxExportService(new FakeQuizRepository());
        Assert.ThrowsAsync<QuizNotFoundException>(async () => await service.Export(Guid.NewGuid()));
    }

    private static QuizAggregate CreateQuiz(string title, params Question[] questions)
    {
        var time = new StubTimeProvider(Now);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(title, questions, Now);
        return quiz;
    }
}
