using System.Globalization;
using System.IO.Compression;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDocxDocumentBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);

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
    public void Write_IncludesPointsInQuestionHeading()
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
                    Choice.Create(Guid.NewGuid(), "4", true)
                ],
                3));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var bytes = QuizDocxWriter.Write(document);

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var xml = word.MainDocumentPart!.Document!.OuterXml;

        Assert.That(document.Questions[0].Points, Is.EqualTo(3));
        Assert.That(xml, Does.Contain("1. (3 б.)"));
    }

    [Test]
    public void Write_OmitsPointsWhenAllQuestionsAreDefault()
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
                    Choice.Create(Guid.NewGuid(), "4", true)
                ]),
            Question.Create(
                Guid.NewGuid(),
                "Чётные?",
                QuestionType.MultipleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "2", true),
                    Choice.Create(Guid.NewGuid(), "3", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var bytes = QuizDocxWriter.Write(document);

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var xml = word.MainDocumentPart!.Document!.OuterXml;

        Assert.That(document.Questions.All(q => q.Points == QuizLimits.DefaultQuestionPoints), Is.True);
        Assert.That(xml, Does.Contain("1. "));
        Assert.That(xml, Does.Contain("2 + 2?"));
        Assert.That(xml, Does.Contain("2. "));
        Assert.That(xml, Does.Contain("Чётные?"));
        Assert.That(xml, Does.Not.Contain("(1 б.)"));
        Assert.That(xml, Does.Not.Contain(" б.)"));
    }

    [Test]
    public void Write_BoldsQuestionNumberPrefixOnly()
    {
        var quiz = CreateQuiz(
            "Алгебра",
            Question.Create(
                Guid.NewGuid(),
                "2 + 2?",
                QuestionType.OpenText,
                "4",
                []));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var bytes = QuizDocxWriter.Write(document);

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var body = word.MainDocumentPart!.Document!.Body!;
        var prompt = body.Elements<Paragraph>()
            .First(paragraph => paragraph.InnerText.StartsWith("1. ", StringComparison.Ordinal));
        var runs = prompt.Elements<Run>().ToList();

        Assert.That(runs, Has.Count.EqualTo(2));
        Assert.That(runs[0].InnerText, Is.EqualTo("1. "));
        Assert.That(runs[0].RunProperties?.GetFirstChild<Bold>(), Is.Not.Null);
        Assert.That(runs[1].InnerText, Is.EqualTo("2 + 2?"));
        Assert.That(runs[1].RunProperties?.GetFirstChild<Bold>(), Is.Null);
    }

    [Test]
    public void Write_UsesParagraphSpacingInsteadOfBlankLinesBetweenQuestions()
    {
        var quiz = CreateQuiz(
            "Алгебра",
            Question.Create(
                Guid.NewGuid(),
                "2 + 2?\n```\na = 2\nb = 3\n```\nКакое изменение исправит вывод?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "3", false),
                    Choice.Create(Guid.NewGuid(), "4", true)
                ]),
            Question.Create(
                Guid.NewGuid(),
                "3 + 3?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "5", false),
                    Choice.Create(Guid.NewGuid(), "6", true)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var bytes = QuizDocxWriter.Write(document);

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var paragraphs = word.MainDocumentPart!.Document!.Body!.Elements<Paragraph>().ToList();

        var title = paragraphs[0];
        Assert.That(title.InnerText, Is.EqualTo("Алгебра"));
        Assert.That(title.ParagraphProperties?.SpacingBetweenLines?.Before?.Value, Is.EqualTo("0"));
        Assert.That(title.ParagraphProperties?.SpacingBetweenLines?.After?.Value, Is.EqualTo("0"));

        var first = paragraphs.First(paragraph => paragraph.InnerText.StartsWith("1. ", StringComparison.Ordinal));
        var second = paragraphs.First(paragraph => paragraph.InnerText.StartsWith("2. ", StringComparison.Ordinal));
        Assert.That(first.ParagraphProperties?.SpacingBetweenLines?.Before?.Value, Is.EqualTo("180"));
        Assert.That(second.ParagraphProperties?.SpacingBetweenLines?.Before?.Value, Is.EqualTo("180"));
        Assert.That(paragraphs.SkipWhile(paragraph => paragraph != title).Skip(1).TakeWhile(paragraph => paragraph != first), Is.Empty);
        Assert.That(
            paragraphs.SkipWhile(paragraph => paragraph != first).Skip(1).TakeWhile(paragraph => paragraph != second)
                .Any(paragraph => paragraph.InnerText.Length == 0),
            Is.False);

        var promptTail = paragraphs.First(paragraph =>
            paragraph.InnerText == "Какое изменение исправит вывод?");
        Assert.That(promptTail.ParagraphProperties?.SpacingBetweenLines?.Before?.Value, Is.EqualTo("0"));
        Assert.That(promptTail.ParagraphProperties?.SpacingBetweenLines?.After?.Value, Is.EqualTo("0"));

        var option = paragraphs.First(paragraph => paragraph.InnerText.StartsWith("А. ", StringComparison.Ordinal));
        Assert.That(paragraphs[paragraphs.IndexOf(promptTail) + 1], Is.SameAs(option));
        Assert.That(option.ParagraphProperties?.SpacingBetweenLines?.Before?.Value, Is.EqualTo("0"));
        Assert.That(option.ParagraphProperties?.SpacingBetweenLines?.After?.Value, Is.EqualTo("80"));
        Assert.That(option.ParagraphProperties?.Indentation?.Left?.Value, Is.EqualTo("240"));
        Assert.That(promptTail.ParagraphProperties?.Indentation?.Left, Is.Null);

        var answersHeading = paragraphs.First(paragraph => paragraph.InnerText == "Ответы");
        Assert.That(answersHeading.ParagraphProperties?.SpacingBetweenLines?.Before?.Value, Is.EqualTo("180"));
        Assert.That(answersHeading.ParagraphProperties?.SpacingBetweenLines?.After?.Value, Is.EqualTo("0"));
        var firstAnswer = paragraphs[paragraphs.IndexOf(answersHeading) + 1];
        Assert.That(firstAnswer.InnerText, Does.StartWith("1. "));
        Assert.That(firstAnswer.ParagraphProperties?.SpacingBetweenLines?.After?.Value, Is.EqualTo("0"));
        Assert.That(firstAnswer.ParagraphProperties?.Indentation?.Left, Is.Null);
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

        var bytes = await new QuizDocxExportService(repository, new FakeQuizImageRepository(), new QuizDocxDocumentBuilder(new Random(1)))
            .Export(quiz.Id);

        Assert.That(bytes.Length, Is.GreaterThan(0));
        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.That(archive.GetEntry("[Content_Types].xml"), Is.Not.Null);
        Assert.That(archive.Entries.Any(entry => entry.FullName.Contains("document.xml", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    public void Write_CodeMarkup_StylesInlineAndBlocksAndDropsMarkers()
    {
        var quiz = CreateQuiz(
            "Код",
            Question.Create(
                Guid.NewGuid(),
                "Look at `print(x)`:\n```\na = 2\nprint(a + 2)\n```",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`4`", true),
                    Choice.Create(Guid.NewGuid(), "5", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var bytes = QuizDocxWriter.Write(document);

        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var main = word.MainDocumentPart
            ?? throw new InvalidOperationException("DOCX is missing the main document part.");
        var wordDocument = main.Document
            ?? throw new InvalidOperationException("DOCX is missing the document body.");
        var xml = wordDocument.OuterXml;

        Assert.That(xml, Does.Contain("Calibri"));
        Assert.That(xml, Does.Contain("Courier New"));
        Assert.That(xml, Does.Contain("w:fill=\"F4F5F7\""));
        Assert.That(xml, Does.Contain("w:fill=\"F7F8FA\""));
        Assert.That(xml, Does.Contain("w:noProof"));
        Assert.That(xml, Does.Contain("w:val=\"ru-RU\""));
        Assert.That(xml, Does.Contain("print(x)"));
        Assert.That(xml, Does.Contain("a = 2"));
        Assert.That(xml, Does.Contain("print(a + 2)"));
        Assert.That(xml, Does.Contain("w:val=\"4F6663\""));
        Assert.That(xml, Does.Not.Contain("`print(x)`"));
        Assert.That(xml, Does.Not.Contain("```"));
        Assert.That(xml, Does.Not.Contain("`4`"));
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

    [Test]
    public void Write_ChoiceFence_IndentsCodeWithTheChoiceLabel()
    {
        const string fenceChoice = "```\nmin := 0;\nfor var i := 1 to n do\n  min := min + a[i];\n```";
        var quiz = CreateQuiz(
            "Код",
            Question.Create(
                Guid.NewGuid(),
                "Какая программа?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), fenceChoice, true),
                    Choice.Create(Guid.NewGuid(), "нет", false)
                ]));

        var bytes = QuizDocxWriter.Write(new QuizDocxDocumentBuilder(new Random(1)).Build(quiz));
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var paragraphs = word.MainDocumentPart!.Document!.Body!.Elements<Paragraph>().ToList();

        var label = paragraphs.First(paragraph =>
            paragraph.InnerText.Length == 3 && paragraph.InnerText.EndsWith(". ", StringComparison.Ordinal));
        Assert.That(label.ParagraphProperties?.Indentation?.Left?.Value, Is.EqualTo("240"));

        var code = paragraphs.First(paragraph =>
            paragraph.InnerText.Contains("min := 0;", StringComparison.Ordinal));
        Assert.That(code.ParagraphProperties?.Indentation?.Left?.Value, Is.EqualTo("400"));
        Assert.That(code.ParagraphProperties?.Shading?.Fill?.Value, Is.EqualTo("F7F8FA"));
    }

    [Test]
    public void Write_PromptStartingWithFence_KeepsNumberPrefixOffCodeBlock()
    {
        var quiz = CreateQuiz(
            "Код",
            Question.Create(
                Guid.NewGuid(),
                "```\na = 2\nprint(a + 2)\n```",
                QuestionType.OpenText,
                "4",
                []));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(
            document.Questions[0].PromptLines[0].Segments[0].Kind,
            Is.EqualTo(QuizDocxSegmentKind.CodeLineNumber));

        var bytes = QuizDocxWriter.Write(document);
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var body = word.MainDocumentPart!.Document!.Body!;
        var paragraphs = body.Elements<DocumentFormat.OpenXml.Wordprocessing.Paragraph>().ToList();

        var prefixParagraph = paragraphs.First(paragraph => paragraph.InnerText.StartsWith("1. ", StringComparison.Ordinal));
        Assert.That(prefixParagraph.InnerText.Trim(), Is.EqualTo("1."));
        Assert.That(prefixParagraph.ParagraphProperties?.Shading, Is.Null);

        var table = body.Elements<Table>().Single();
        var tableProperties = table.GetFirstChild<TableProperties>();
        Assert.That(tableProperties?.TableWidth?.Type?.Value, Is.EqualTo(TableWidthUnitValues.Dxa));
        Assert.That(tableProperties?.TableWidth?.Width?.Value, Is.EqualTo("9070"));
        Assert.That(tableProperties?.TableLayout?.Type?.Value, Is.EqualTo(TableLayoutValues.Fixed));
        Assert.That(tableProperties?.TableIndentation?.Width?.Value, Is.EqualTo(288));
        var tableBorders = tableProperties?.GetFirstChild<TableBorders>();
        Assert.That(tableBorders?.GetFirstChild<LeftBorder>()?.Val?.Value, Is.EqualTo(BorderValues.Nil));
        Assert.That(
            tableBorders?.GetFirstChild<InsideVerticalBorder>()?.Val?.Value,
            Is.EqualTo(BorderValues.Single));
        var gridColumns = table.GetFirstChild<TableGrid>()?.Elements<GridColumn>().ToList();
        Assert.That(gridColumns, Is.Not.Null);
        Assert.That(gridColumns, Has.Count.EqualTo(2));
        Assert.That(gridColumns![0].Width?.Value, Is.EqualTo("264"));
        Assert.That(gridColumns[1].Width?.Value, Is.EqualTo("8806"));

        var rows = table.Elements<TableRow>().ToList();
        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(CellText(rows[0], 0), Is.EqualTo("1"));
        Assert.That(CellText(rows[0], 1), Is.EqualTo("a = 2"));
        Assert.That(CellText(rows[1], 0), Is.EqualTo("2"));
        Assert.That(CellText(rows[1], 1), Is.EqualTo("print(a + 2)"));
        var numberCellWidth = rows[0].Elements<TableCell>().First().TableCellProperties?.TableCellWidth;
        Assert.That(numberCellWidth?.Type?.Value, Is.EqualTo(TableWidthUnitValues.Dxa));
        Assert.That(numberCellWidth?.Width?.Value, Is.EqualTo("264"));
        var codeCellWidth = rows[0].Elements<TableCell>().ElementAt(1).TableCellProperties?.TableCellWidth;
        Assert.That(codeCellWidth?.Type?.Value, Is.EqualTo(TableWidthUnitValues.Dxa));
        Assert.That(codeCellWidth?.Width?.Value, Is.EqualTo("8806"));
        Assert.That(
            rows.SelectMany(row => row.Elements<TableCell>()).All(cell =>
                cell.TableCellProperties?.Shading?.Fill?.Value == "F7F8FA"),
            Is.True);
    }

    [Test]
    public void Write_PromptTable_EmitsBorderedTableWithHeaderShadingAndAlignments()
    {
        var quiz = CreateQuiz(
            "Таблица",
            Question.Create(
                Guid.NewGuid(),
                "Look:\n| A | B | C |\n|:--- | :---: | ---:|\n| 0 | 1 | `=A1+B1` |\nWhat is C?",
                QuestionType.OpenText,
                "1",
                []));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(document.Questions[0].PromptLines.Count(line => line.Table is not null), Is.EqualTo(1));

        var bytes = QuizDocxWriter.Write(document);
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var body = word.MainDocumentPart!.Document!.Body!;
        var table = body.Elements<Table>().Single();
        var tableProperties = table.GetFirstChild<TableProperties>();
        Assert.That(tableProperties?.TableWidth?.Type?.Value, Is.EqualTo(TableWidthUnitValues.Dxa));
        Assert.That(
            int.Parse(tableProperties?.TableWidth?.Width?.Value ?? "0", CultureInfo.InvariantCulture),
            Is.LessThan(9070));
        Assert.That(tableProperties?.TableLayout?.Type?.Value, Is.EqualTo(TableLayoutValues.Fixed));
        Assert.That(tableProperties?.TableIndentation?.Width?.Value, Is.EqualTo(288));
        var borders = tableProperties?.GetFirstChild<TableBorders>();
        Assert.That(borders?.GetFirstChild<TopBorder>()?.Val?.Value, Is.EqualTo(BorderValues.Single));
        Assert.That(borders?.GetFirstChild<TopBorder>()?.Color?.Value, Is.EqualTo("C8CCD0"));
        Assert.That(borders?.GetFirstChild<InsideVerticalBorder>()?.Val?.Value, Is.EqualTo(BorderValues.Single));

        var rows = table.Elements<TableRow>().ToList();
        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(rows[0].TableRowProperties?.GetFirstChild<TableHeader>(), Is.Not.Null);
        Assert.That(
            rows.All(row => row.TableRowProperties?.GetFirstChild<CantSplit>() is not null),
            Is.True);
        Assert.That(CellText(rows[0], 0), Is.EqualTo("A"));
        Assert.That(CellText(rows[0], 1), Is.EqualTo("B"));
        Assert.That(CellText(rows[0], 2), Is.EqualTo("C"));
        Assert.That(
            rows[0].Elements<TableCell>().All(cell =>
                cell.TableCellProperties?.Shading?.Fill?.Value == "F7F8FA"),
            Is.True);
        Assert.That(
            rows[1].Elements<TableCell>().All(cell =>
                cell.TableCellProperties?.Shading is null),
            Is.True);
        Assert.That(
            rows[0].Descendants<Run>().All(run => run.RunProperties?.Bold is not null),
            Is.True);

        Assert.That(CellJustification(rows[0], 0), Is.EqualTo(JustificationValues.Left));
        Assert.That(CellJustification(rows[0], 1), Is.EqualTo(JustificationValues.Center));
        Assert.That(CellJustification(rows[0], 2), Is.EqualTo(JustificationValues.Right));
        Assert.That(CellText(rows[1], 0), Is.EqualTo("0"));
        Assert.That(CellText(rows[1], 1), Is.EqualTo("1"));
        Assert.That(CellText(rows[1], 2), Is.EqualTo("=A1+B1"));
        var formulaRun = rows[1].Elements<TableCell>().ElementAt(2).Descendants<Run>().Single();
        Assert.That(formulaRun.RunProperties?.Shading?.Fill?.Value, Is.EqualTo("F4F5F7"));
        Assert.That(formulaRun.RunProperties?.Bold, Is.Null);
        Assert.That(body.InnerText, Does.Contain("What is C?"));

        var formulaWidth = CellWidthTwips(rows[0], 2);
        var firstWidth = CellWidthTwips(rows[0], 0);
        Assert.That(formulaWidth, Is.GreaterThan(firstWidth));
    }

    [Test]
    public void Write_PromptTable_ShadesFirstBodyColumnWhenTopLeftHeaderIsEmpty()
    {
        var quiz = CreateQuiz(
            "Таблица",
            Question.Create(
                Guid.NewGuid(),
                "Look:\n| | A | B |\n| :---: | ---: | ---: |\n| 1 | 2 | 5 |\n| 2 | 3 | 6 |\nWhat is B2?",
                QuestionType.OpenText,
                "6",
                []));

        var bytes = QuizDocxWriter.Write(new QuizDocxDocumentBuilder(new Random(1)).Build(quiz));
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var table = word.MainDocumentPart!.Document!.Body!.Elements<Table>().Single();
        var rows = table.Elements<TableRow>().ToList();
        Assert.That(rows, Has.Count.EqualTo(3));
        Assert.That(rows[0].TableRowProperties?.GetFirstChild<TableHeader>(), Is.Not.Null);
        Assert.That(rows[1].TableRowProperties?.GetFirstChild<TableHeader>(), Is.Null);
        Assert.That(rows[2].TableRowProperties?.GetFirstChild<TableHeader>(), Is.Null);
        Assert.That(CellText(rows[0], 0), Is.EqualTo(string.Empty));
        Assert.That(CellText(rows[0], 1), Is.EqualTo("A"));
        Assert.That(CellText(rows[0], 2), Is.EqualTo("B"));
        Assert.That(CellText(rows[1], 0), Is.EqualTo("1"));
        Assert.That(CellText(rows[1], 1), Is.EqualTo("2"));
        Assert.That(CellText(rows[1], 2), Is.EqualTo("5"));
        Assert.That(CellText(rows[2], 0), Is.EqualTo("2"));
        Assert.That(CellText(rows[2], 1), Is.EqualTo("3"));
        Assert.That(CellText(rows[2], 2), Is.EqualTo("6"));

        Assert.That(
            rows[0].Elements<TableCell>().All(cell =>
                cell.TableCellProperties?.Shading?.Fill?.Value == "F7F8FA"),
            Is.True);
        Assert.That(
            rows[1].Elements<TableCell>().ElementAt(0).TableCellProperties?.Shading?.Fill?.Value,
            Is.EqualTo("F7F8FA"));
        Assert.That(
            rows[1].Elements<TableCell>().Skip(1).All(cell =>
                cell.TableCellProperties?.Shading is null),
            Is.True);
        Assert.That(
            rows[2].Elements<TableCell>().ElementAt(0).TableCellProperties?.Shading?.Fill?.Value,
            Is.EqualTo("F7F8FA"));
        Assert.That(
            rows[2].Elements<TableCell>().Skip(1).All(cell =>
                cell.TableCellProperties?.Shading is null),
            Is.True);
        Assert.That(
            rows[1].Elements<TableCell>().ElementAt(0).Descendants<Run>()
                .All(run => run.RunProperties?.Bold is not null),
            Is.True);
        Assert.That(
            rows[1].Elements<TableCell>().ElementAt(1).Descendants<Run>()
                .All(run => run.RunProperties?.Bold is null),
            Is.True);
    }

    [Test]
    public void Write_PromptTable_DoesNotShadeBodyColumnWhenCornerIsInlineCode()
    {
        var quiz = CreateQuiz(
            "Таблица",
            Question.Create(
                Guid.NewGuid(),
                "| `x` | A | B |\n| --- | --- | --- |\n| 1 | 2 | 5 |",
                QuestionType.OpenText,
                "2",
                []));

        var bytes = QuizDocxWriter.Write(new QuizDocxDocumentBuilder(new Random(1)).Build(quiz));
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var rows = word.MainDocumentPart!.Document!.Body!.Elements<Table>().Single()
            .Elements<TableRow>().ToList();
        Assert.That(CellText(rows[0], 0), Is.EqualTo("x"));
        Assert.That(
            rows[1].Elements<TableCell>().All(cell =>
                cell.TableCellProperties?.Shading is null),
            Is.True);
    }

    [Test]
    public void Write_PromptTable_SizesColumnsToContentInsteadOfPageWidth()
    {
        var quiz = CreateQuiz(
            "Таблица",
            Question.Create(
                Guid.NewGuid(),
                "| 1 | longer header |\n| --- | --- |\n| 3 | 4 |",
                QuestionType.OpenText,
                "1",
                []));

        var bytes = QuizDocxWriter.Write(new QuizDocxDocumentBuilder(new Random(1)).Build(quiz));
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var table = word.MainDocumentPart!.Document!.Body!.Elements<Table>().Single();
        var width = int.Parse(
            table.GetFirstChild<TableProperties>()?.TableWidth?.Width?.Value ?? "0",
            CultureInfo.InvariantCulture);
        var rows = table.Elements<TableRow>().ToList();
        var narrow = CellWidthTwips(rows[0], 0);
        var wide = CellWidthTwips(rows[0], 1);

        Assert.That(width, Is.EqualTo(narrow + wide));
        Assert.That(width, Is.LessThan(9070));
        Assert.That(wide, Is.GreaterThan(narrow));
        Assert.That(table.GetFirstChild<TableProperties>()?.TableLayout?.Type?.Value, Is.EqualTo(TableLayoutValues.Fixed));
    }

    [Test]
    public void Write_PromptTable_ScalesWideColumnsWithoutIntOverflow()
    {
        var longCell = new string('x', 2000);
        var quiz = CreateQuiz(
            "Таблица",
            Question.Create(
                Guid.NewGuid(),
                $"| {longCell} | y |\n| --- | --- |\n| 1 | 2 |",
                QuestionType.OpenText,
                "1",
                []));

        var bytes = QuizDocxWriter.Write(new QuizDocxDocumentBuilder(new Random(1)).Build(quiz));
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var table = word.MainDocumentPart!.Document!.Body!.Elements<Table>().Single();
        var rows = table.Elements<TableRow>().ToList();
        var wide = CellWidthTwips(rows[0], 0);
        var narrow = CellWidthTwips(rows[0], 1);
        var total = int.Parse(
            table.GetFirstChild<TableProperties>()?.TableWidth?.Width?.Value ?? "0",
            CultureInfo.InvariantCulture);

        Assert.That(total, Is.EqualTo(9070));
        Assert.That(wide + narrow, Is.EqualTo(9070));
        Assert.That(wide, Is.GreaterThan(8000));
        Assert.That(narrow, Is.GreaterThan(1));
    }

    [Test]
    public void Write_PromptStartingWithTable_KeepsNumberPrefixOffTable()
    {
        var quiz = CreateQuiz(
            "Таблица",
            Question.Create(
                Guid.NewGuid(),
                "| A | B |\n| --- | --- |\n| 1 | 0 |",
                QuestionType.OpenText,
                "1",
                []));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(document.Questions[0].PromptLines[0].Table, Is.Not.Null);

        var bytes = QuizDocxWriter.Write(document);
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        var body = word.MainDocumentPart!.Document!.Body!;
        var paragraphs = body.Elements<Paragraph>().ToList();
        var prefixParagraph = paragraphs.First(paragraph =>
            paragraph.InnerText.StartsWith("1. ", StringComparison.Ordinal));
        Assert.That(prefixParagraph.InnerText.Trim(), Is.EqualTo("1."));
        Assert.That(prefixParagraph.ParagraphProperties?.Shading, Is.Null);
        Assert.That(body.Elements<Table>().Count(), Is.EqualTo(1));
    }

    [Test]
    public void Write_ChoicePipeTable_StaysPlainText()
    {
        const string tableChoice = "| A | B |\n| --- | --- |\n| 1 | 0 |";
        var quiz = CreateQuiz(
            "Таблица",
            Question.Create(
                Guid.NewGuid(),
                "Какой вариант?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), tableChoice, true),
                    Choice.Create(Guid.NewGuid(), "нет", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(document.Questions[0].PromptLines.All(line => line.Table is null), Is.True);
        Assert.That(document.Questions[0].OptionLines.All(line => line.Table is null), Is.True);
        var optionTexts = FlattenLines(document.Questions[0].OptionLines);
        Assert.That(optionTexts, Does.Contain("| --- | --- |"));
        Assert.That(
            optionTexts.Any(line => line.Contains("| A | B |", StringComparison.Ordinal)),
            Is.True);

        var bytes = QuizDocxWriter.Write(document);
        using var stream = new MemoryStream(bytes);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.That(word.MainDocumentPart!.Document!.Body!.Elements<Table>(), Is.Empty);
        Assert.That(word.MainDocumentPart.Document.Body.InnerText, Does.Contain("| A | B |"));
    }

    [Test]
    public void Export_MissingQuiz_Throws()
    {
        var service = new QuizDocxExportService(new FakeQuizRepository(), new FakeQuizImageRepository());
        Assert.ThrowsAsync<QuizNotFoundException>(async () => await service.Export(Guid.NewGuid()));
    }

    [Test]
    public async Task Export_EmbedsQuestionImagePart()
    {
        var repository = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var image = QuizImage.Create(TestImages.TinyPng, Now);
        await images.AddIfMissing(image);

        var quiz = CreateQuiz(
            "С картинкой",
            Question.Create(
                Guid.NewGuid(),
                "Что на рисунке?",
                QuestionType.OpenText,
                "пиксель",
                [],
                imageId: image.Id));
        await repository.Add(quiz);

        var bytes = await new QuizDocxExportService(
                repository,
                images,
                new QuizDocxDocumentBuilder(new Random(1)))
            .Export(quiz.Id);

        using var document = WordprocessingDocument.Open(new MemoryStream(bytes), false);
        var imageParts = document.MainDocumentPart!.ImageParts.ToList();
        Assert.That(imageParts, Has.Count.EqualTo(1));
        await using var partStream = imageParts[0].GetStream();
        using var memory = new MemoryStream();
        await partStream.CopyToAsync(memory);
        Assert.That(memory.ToArray(), Is.EqualTo(TestImages.TinyPng));
    }

    [Test]
    public async Task Export_MissingImage_Throws()
    {
        var repository = new FakeQuizRepository();
        var missingId = new string('c', 64);
        var quiz = CreateQuiz(
            "Битая ссылка",
            Question.Create(
                Guid.NewGuid(),
                "Prompt",
                QuestionType.OpenText,
                "a",
                [],
                imageId: missingId));
        await repository.Add(quiz);

        var ex = Assert.ThrowsAsync<InvalidQuizException>(async () =>
            await new QuizDocxExportService(repository, new FakeQuizImageRepository()).Export(quiz.Id));

        Assert.That(ex!.Message, Does.Contain("не найдено"));
        Assert.That(ex.Message, Does.Contain(missingId));
    }

    private static QuizAggregate CreateQuiz(string title, params Question[] questions)
    {
        var time = new StubTimeProvider(Now);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(title, questions, Now);
        return quiz;
    }

    private static string[] FlattenLines(IReadOnlyList<QuizDocxLine> lines) =>
        lines.Select(QuizDocxPlainText.Flatten).ToArray();

    private static string CellText(TableRow row, int cellIndex) =>
        row.Elements<TableCell>().ElementAt(cellIndex).InnerText;

    private static JustificationValues? CellJustification(TableRow row, int cellIndex) =>
        row.Elements<TableCell>().ElementAt(cellIndex)
            .GetFirstChild<Paragraph>()
            ?.ParagraphProperties
            ?.Justification
            ?.Val
            ?.Value;

    private static int CellWidthTwips(TableRow row, int cellIndex) =>
        int.Parse(
            row.Elements<TableCell>().ElementAt(cellIndex).TableCellProperties?.TableCellWidth?.Width?.Value
            ?? "0",
            CultureInfo.InvariantCulture);
}
