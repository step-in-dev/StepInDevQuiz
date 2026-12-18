using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.QuizDocxTestHelpers;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDocxDocumentBuilderTests
{
    private static readonly char[] CyrillicAbc = ['А', 'Б', 'В'];

    private static readonly string[] SingleChoiceCanonical = ["3", "4", "5"];

    private static readonly string[] MultipleChoiceCanonical = ["2", "3", "4"];

    private static readonly string[] OrderCanonical = ["Первый", "Второй", "Третий"];

    private static readonly string[] MatchingTerms = ["1. термин1", "2. термин2", "3. термин3"];

    private static readonly string[] MatchingCanonicalMeanings = ["значение1", "значение2", "значение3"];

    [Test]
    public void Build_SingleAndMultipleChoice_ShufflesWithoutMutatingQuizAndAnswerLettersMatchDisplay()
    {
        var singleIds = new[]
        {
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Guid.Parse("33333333-3333-3333-3333-333333333333")
        };
        var multiIds = new[]
        {
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc")
        };
        var quiz = CreateQuiz(
            "Алгебра",
            Question.Create(
                Guid.NewGuid(),
                "2 + 2?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(singleIds[0], "3", false),
                    Choice.Create(singleIds[1], "4", true),
                    Choice.Create(singleIds[2], "5", false)
                ]),
            Question.Create(
                Guid.NewGuid(),
                "Чётные?",
                QuestionType.MultipleChoice,
                string.Empty,
                [
                    Choice.Create(multiIds[0], "2", true),
                    Choice.Create(multiIds[1], "3", false),
                    Choice.Create(multiIds[2], "4", true)
                ]));

        var originalSingleOrder = quiz.Questions[0].Choices.Select(choice => choice.Id).ToList();
        var originalMultiOrder = quiz.Questions[1].Choices.Select(choice => choice.Id).ToList();
        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);

        Assert.That(document.Title, Is.EqualTo("Алгебра"));
        Assert.That(document.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(quiz.Questions[0].Choices.Select(choice => choice.Id), Is.EqualTo(originalSingleOrder));
        Assert.That(quiz.Questions[1].Choices.Select(choice => choice.Id), Is.EqualTo(originalMultiOrder));

        var singleOptions = FlattenLines(document.Questions[0].OptionLines);
        Assert.That(singleOptions.Select(line => line[0]), Is.EqualTo(CyrillicAbc));
        var singleDisplayTexts = singleOptions.Select(line => line[3..]).ToList();
        Assert.That(singleDisplayTexts, Is.Not.EqualTo(SingleChoiceCanonical));
        var singleLetterByText = singleOptions.ToDictionary(
            line => line[3..],
            line => line[0].ToString());
        Assert.That(
            QuizDocxPlainText.Flatten(document.Answers[0].Segments),
            Is.EqualTo(singleLetterByText["4"]));

        var multiOptions = FlattenLines(document.Questions[1].OptionLines);
        Assert.That(multiOptions.Select(line => line[0]), Is.EqualTo(CyrillicAbc));
        var multiDisplayTexts = multiOptions.Select(line => line[3..]).ToList();
        Assert.That(multiDisplayTexts, Is.Not.EqualTo(MultipleChoiceCanonical));
        var multiLetterByText = multiOptions.ToDictionary(
            line => line[3..],
            line => line[0].ToString());
        var expectedMultiAnswer = string.Join(
            ", ",
            multiDisplayTexts
                .Where(text => text is "2" or "4")
                .Select(text => multiLetterByText[text]));
        Assert.That(
            QuizDocxPlainText.Flatten(document.Answers[1].Segments),
            Is.EqualTo(expectedMultiAnswer));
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
        Assert.That(QuizDocxPlainText.Flatten(document.Answers[0].Segments), Is.EqualTo("Париж"));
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

        var flatOptions = FlattenLines(document.Questions[0].OptionLines);
        Assert.That(flatOptions.Select(line => line[0]), Is.EqualTo(CyrillicAbc));

        var displayTexts = flatOptions.Select(line => line[3..]).ToList();
        Assert.That(displayTexts, Is.Not.EqualTo(OrderCanonical));

        var letterByText = flatOptions.ToDictionary(
            line => line[3..],
            line => line[0].ToString());
        var expectedAnswer = string.Join(", ", OrderCanonical.Select(text => letterByText[text]));
        Assert.That(QuizDocxPlainText.Flatten(document.Answers[0].Segments), Is.EqualTo(expectedAnswer));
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
        Assert.That(FlattenLines(document.Questions[0].MatchingTerms), Is.EqualTo(MatchingTerms));

        var flatMeanings = FlattenLines(document.Questions[0].MatchingMeanings);
        Assert.That(flatMeanings.Length, Is.EqualTo(3));
        Assert.That(flatMeanings.Select(line => line[0]), Is.EqualTo(CyrillicAbc));

        var meaningTexts = flatMeanings.Select(line => line[3..]).ToList();
        Assert.That(meaningTexts, Is.Not.EqualTo(MatchingCanonicalMeanings));

        var letterByMeaning = flatMeanings.ToDictionary(
            line => line[3..],
            line => line[0].ToString());
        var expected = string.Join(
            ", ",
            MatchingCanonicalMeanings.Select((meaning, index) => $"{index + 1} — {letterByMeaning[meaning]}"));
        Assert.That(QuizDocxPlainText.Flatten(document.Answers[0].Segments), Is.EqualTo(expected));
    }

    [Test]
    public void Build_EmptyTitle_UsesDefault()
    {
        var quiz = CreateQuiz(string.Empty);
        var document = new QuizDocxDocumentBuilder().Build(quiz);
        Assert.That(document.Title, Is.EqualTo("Тест"));
    }

    [Test]
    public void Build_PromptWithFenceAndBackticks_ProducesRichSegmentsWithoutMarkers()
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

        var prompt = document.Questions[0].PromptLines;
        Assert.That(prompt, Has.Count.EqualTo(3));
        Assert.That(prompt[0].Segments[0], Is.EqualTo(
            new QuizDocxSegment(QuizDocxSegmentKind.Text, "What does this print? Write the number only.")));
        Assert.That(prompt[1].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLineNumber, "1  "),
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "a = 2")
        }));
        Assert.That(prompt[2].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLineNumber, "2  "),
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "print(a + 2)")
        }));

        var codeOption = document.Questions[0].OptionLines
            .Single(line => line.Segments.Any(segment => segment.Kind == QuizDocxSegmentKind.InlineCode));
        Assert.That(codeOption.Segments, Has.Exactly(2).Items);
        Assert.That(codeOption.Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.Text));
        Assert.That(codeOption.Segments[0].Text, Does.Match(@"^[А-Я]\. $"));
        Assert.That(codeOption.Segments[1], Is.EqualTo(
            new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, "4")));
        Assert.That(string.Join('\n', FlattenLines(prompt)), Does.Not.Contain("```"));
        Assert.That(QuizDocxPlainText.Flatten(codeOption), Does.Not.Contain('`'));
    }

    [Test]
    public void Build_ChoiceThatIsOnlyFence_KeepsLabelOffCodeLines()
    {
        const string fenceChoice = "```\nif is_free_right():\nmove_right()\n```";
        var quiz = CreateQuiz(
            "Робот",
            Question.Create(
                Guid.NewGuid(),
                "Какая программа?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), fenceChoice, true),
                    Choice.Create(Guid.NewGuid(), "нет", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var options = document.Questions[0].OptionLines;
        var firstCodeIndex = -1;
        for (var index = 0; index < options.Count; index++)
        {
            if (options[index].Segments.Count == 1
                && options[index].Segments[0].Kind == QuizDocxSegmentKind.CodeLine)
            {
                firstCodeIndex = index;
                break;
            }
        }

        Assert.That(firstCodeIndex, Is.GreaterThan(0));
        Assert.That(options[firstCodeIndex - 1].Segments, Has.Exactly(1).Items);
        Assert.That(options[firstCodeIndex - 1].Segments[0].Text, Does.Match(@"^[А-Я]\. $"));
        Assert.That(options[firstCodeIndex].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "if is_free_right():")
        }));
        Assert.That(options[firstCodeIndex + 1].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "move_right()")
        }));
        Assert.That(
            options.Any(line =>
                line.Segments.Count > 1
                && line.Segments[0].Kind == QuizDocxSegmentKind.Text
                && line.Segments.Skip(1).Any(segment => segment.Kind == QuizDocxSegmentKind.CodeLine)),
            Is.False);
    }
}
