using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class QuizTests
{
    [Test]
    public void Create_StartsEmpty()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

        var quiz = QuizAggregate.Create(time);

        Assert.That(quiz.Id, Is.Not.EqualTo(Guid.Empty));
        Assert.That(JoinCode.IsValid(quiz.Code), Is.True);
        Assert.That(quiz.Title, Is.Empty);
        Assert.That(quiz.FolderId, Is.Null);
        Assert.That(quiz.Questions, Is.Empty);
        Assert.That(quiz.Mode, Is.EqualTo(QuizMode.Control));
        Assert.That(quiz.TimeLimitMinutes, Is.EqualTo(QuizLimits.DefaultTimeLimitMinutes));
        Assert.That(quiz.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
        Assert.That(quiz.CreatedAt, Is.EqualTo(time.UtcNow));
        Assert.That(quiz.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public void SetTakingSettings_AcceptsValidModeAndTimeLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var later = time.UtcNow.AddMinutes(1);

        var scaleId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        quiz.SetTakingSettings(QuizMode.Control, 15, scaleId, QuestionShuffle.ByPoints, later);

        Assert.That(quiz.Mode, Is.EqualTo(QuizMode.Control));
        Assert.That(quiz.TimeLimitMinutes, Is.EqualTo(15));
        Assert.That(quiz.MarkScaleId, Is.EqualTo(scaleId));
        Assert.That(quiz.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
        Assert.That(quiz.UpdatedAt, Is.EqualTo(later));

        quiz.SetTakingSettings(QuizMode.Practice, 20, null, QuestionShuffle.None, later.AddMinutes(1));
        Assert.That(quiz.Mode, Is.EqualTo(QuizMode.Practice));
        Assert.That(quiz.TimeLimitMinutes, Is.EqualTo(20));
        Assert.That(quiz.MarkScaleId, Is.Null);
        Assert.That(quiz.QuestionShuffle, Is.EqualTo(QuestionShuffle.None));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(61)]
    public void SetTakingSettings_RejectsOutOfRangeTimeLimit(int minutes)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);

        var ex = Assert.Throws<InvalidQuizException>(() =>
            quiz.SetTakingSettings(
                QuizMode.Control,
                minutes,
                null,
                QuestionShuffle.All,
                time.UtcNow));

        Assert.That(
            ex!.Message,
            Is.EqualTo(
                $"Ограничение времени — от {QuizLimits.MinTimeLimitMinutes} до {QuizLimits.MaxTimeLimitMinutes} минут."));
    }

    [Test]
    public void SetTakingSettings_RejectsUndefinedMode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var undefined = (QuizMode)42;

        var ex = Assert.Throws<InvalidQuizException>(() =>
            quiz.SetTakingSettings(
                undefined,
                QuizLimits.DefaultTimeLimitMinutes,
                null,
                QuestionShuffle.All,
                time.UtcNow));

        Assert.That(ex!.Message, Is.EqualTo($"Неизвестный режим теста «{undefined}»."));
    }

    [Test]
    public void SetTakingSettings_RejectsUndefinedQuestionShuffle()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var undefined = (QuestionShuffle)42;

        var ex = Assert.Throws<InvalidQuizException>(() =>
            quiz.SetTakingSettings(
                QuizMode.Control,
                QuizLimits.DefaultTimeLimitMinutes,
                null,
                undefined,
                time.UtcNow));

        Assert.That(ex!.Message, Is.EqualTo($"Неизвестный порядок вопросов «{undefined}»."));
    }

    [Test]
    public void Create_RejectsUndefinedMode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var undefined = (QuizMode)99;

        var ex = Assert.Throws<InvalidQuizException>(() =>
            QuizAggregate.Create(time, mode: undefined));

        Assert.That(ex!.Message, Is.EqualTo($"Неизвестный режим теста «{undefined}»."));
    }

    [Test]
    public void Create_RejectsUndefinedQuestionShuffle()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var undefined = (QuestionShuffle)99;

        var ex = Assert.Throws<InvalidQuizException>(() =>
            QuizAggregate.Create(time, questionShuffle: undefined));

        Assert.That(ex!.Message, Is.EqualTo($"Неизвестный порядок вопросов «{undefined}»."));
    }

    [Test]
    public void RegenerateCode_AssignsNewValidCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var original = quiz.Code;
        time.UtcNow = time.UtcNow.AddMinutes(1);

        quiz.RegenerateCode(time.UtcNow);

        Assert.That(quiz.Code, Is.Not.EqualTo(original));
        Assert.That(JoinCode.IsValid(quiz.Code), Is.True);
        Assert.That(quiz.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public void Create_WithFolder_SetsFolderId()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var folderId = Guid.NewGuid();

        var quiz = QuizAggregate.Create(time, folderId);

        Assert.That(quiz.FolderId, Is.EqualTo(folderId));
    }

    [Test]
    public void MoveToFolder_UpdatesFolderAndTimestamp()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var folderId = Guid.NewGuid();
        var later = time.UtcNow.AddMinutes(5);

        quiz.MoveToFolder(folderId, later);

        Assert.That(quiz.FolderId, Is.EqualTo(folderId));
        Assert.That(quiz.UpdatedAt, Is.EqualTo(later));

        quiz.MoveToFolder(null, later.AddMinutes(1));
        Assert.That(quiz.FolderId, Is.Null);
    }

    [Test]
    public void ReplaceContent_AllowsEmptyQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var later = time.UtcNow.AddMinutes(5);

        quiz.ReplaceContent(string.Empty, [], later);

        Assert.That(quiz.Title, Is.Empty);
        Assert.That(quiz.Questions, Is.Empty);
        Assert.That(quiz.UpdatedAt, Is.EqualTo(later));
    }

    [Test]
    public void ReplaceContent_KeepsSingleCorrectChoice()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var correct = Choice.Create(Guid.NewGuid(), "4", true);
        var other = Choice.Create(Guid.NewGuid(), "5", false);
        var question = Question.Create(Guid.NewGuid(), "What is 2 + 2?", QuestionType.SingleChoice, string.Empty, [correct, other]);

        quiz.ReplaceContent("Arithmetic", [question], time.UtcNow);

        Assert.That(quiz.Title, Is.EqualTo("Arithmetic"));
        Assert.That(quiz.Questions, Has.Count.EqualTo(1));
        Assert.That(quiz.Questions[0].Choices[0].IsCorrect, Is.True);
        Assert.That(quiz.Questions[0].Choices[1].IsCorrect, Is.False);
    }

    [Test]
    public void ReplaceContent_RejectsDuplicateQuestionIds()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var sharedId = Guid.NewGuid();
        var first = Question.Create(sharedId, "One", QuestionType.SingleChoice, string.Empty, [Choice.Create(Guid.NewGuid(), "A", false), Choice.Create(Guid.NewGuid(), "B", false)]);
        var second = Question.Create(sharedId, "Two", QuestionType.SingleChoice, string.Empty, [Choice.Create(Guid.NewGuid(), "C", false), Choice.Create(Guid.NewGuid(), "D", false)]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [first, second], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain(sharedId.ToString()));
    }

    [Test]
    public void ReplaceContent_RejectsDuplicateChoiceIds()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var sharedChoiceId = Guid.NewGuid();
        var first = Question.Create(Guid.NewGuid(), "One", QuestionType.SingleChoice, string.Empty, [Choice.Create(sharedChoiceId, "A", false), Choice.Create(Guid.NewGuid(), "B", false)]);
        var second = Question.Create(Guid.NewGuid(), "Two", QuestionType.SingleChoice, string.Empty, [Choice.Create(sharedChoiceId, "C", false), Choice.Create(Guid.NewGuid(), "D", false)]);

        Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [first, second], time.UtcNow));
    }

    [Test]
    public void ReplaceContent_RejectsTwoCorrectChoices()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick one",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", true)]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("больше одного верного варианта"));
    }

    [TestCase(0)]
    [TestCase(6)]
    public void ReplaceContent_RejectsPointsOutOfRange(int points)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick one",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", false)],
            new QuestionOptions(Points: points));

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("баллы должны быть от 1 до 5"));
    }

    [Test]
    public void ReplaceContent_PersistsQuestionPoints()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick one",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", false)],
            new QuestionOptions(Points: 4));

        quiz.ReplaceContent("Title", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Points, Is.EqualTo(4));
    }

    [Test]
    public void ReplaceContent_UpdatesExistingQuestionInPlace()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var questionId = Guid.NewGuid();
        var choiceId = Guid.NewGuid();
        var first = Question.Create(
            questionId,
            "Old prompt",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(choiceId, "Old", false), Choice.Create(Guid.NewGuid(), "Other", false)]);
        quiz.ReplaceContent("Old", [first], time.UtcNow);
        var originalQuestion = quiz.Questions[0];

        var updated = Question.Create(
            questionId,
            "New prompt",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(choiceId, "New", true), Choice.Create(Guid.NewGuid(), "Else", false)]);
        quiz.ReplaceContent("New", [updated], time.UtcNow.AddMinutes(1));

        Assert.That(quiz.Questions[0], Is.SameAs(originalQuestion));
        Assert.That(quiz.Questions[0].Prompt, Is.EqualTo("New prompt"));
        Assert.That(quiz.Questions[0].Choices[0].Id, Is.EqualTo(choiceId));
        Assert.That(quiz.Questions[0].Choices[0].Text, Is.EqualTo("New"));
        Assert.That(quiz.Questions[0].Choices[0].IsCorrect, Is.True);
    }

    [Test]
    public void ReplaceContent_AllowsTwoCorrectChoicesForMultipleChoice()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick any",
            QuestionType.MultipleChoice,
            string.Empty,
            [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", true)]);

        quiz.ReplaceContent("Title", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Type, Is.EqualTo(QuestionType.MultipleChoice));
        Assert.That(quiz.Questions[0].Choices[0].IsCorrect, Is.True);
        Assert.That(quiz.Questions[0].Choices[1].IsCorrect, Is.True);
    }

    [Test]
    public void ReplaceContent_ChangesTypeInPlace()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var questionId = Guid.NewGuid();
        var firstChoiceId = Guid.NewGuid();
        var secondChoiceId = Guid.NewGuid();
        var first = Question.Create(
            questionId,
            "Pick one",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(firstChoiceId, "A", true), Choice.Create(secondChoiceId, "B", false)]);
        quiz.ReplaceContent("Title", [first], time.UtcNow);
        var originalQuestion = quiz.Questions[0];

        var updated = Question.Create(
            questionId,
            "Pick any",
            QuestionType.MultipleChoice,
            string.Empty,
            [Choice.Create(firstChoiceId, "A", true), Choice.Create(secondChoiceId, "B", true)]);
        quiz.ReplaceContent("Title", [updated], time.UtcNow.AddMinutes(1));

        Assert.That(quiz.Questions[0], Is.SameAs(originalQuestion));
        Assert.That(quiz.Questions[0].Type, Is.EqualTo(QuestionType.MultipleChoice));
        Assert.That(quiz.Questions[0].Prompt, Is.EqualTo("Pick any"));
        Assert.That(quiz.Questions[0].Choices[0].IsCorrect, Is.True);
        Assert.That(quiz.Questions[0].Choices[1].IsCorrect, Is.True);
    }

    [Test]
    public void ReplaceContent_AllowsOpenTextAcceptedAnswer()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Capital of France?",
            QuestionType.OpenText,
            "Paris",
            []);

        quiz.ReplaceContent("Geography", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(quiz.Questions[0].AcceptedAnswer, Is.EqualTo("Paris"));
        Assert.That(quiz.Questions[0].Choices, Is.Empty);
    }

    [Test]
    public void ReplaceContent_RejectsChoicesOnOpenText()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Capital of France?",
            QuestionType.OpenText,
            "Paris",
            [Choice.Create(Guid.NewGuid(), "Paris", true)]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("есть варианты"));
    }

    [Test]
    public void ReplaceContent_RejectsAcceptedAnswerOnSingleChoice()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick one",
            QuestionType.SingleChoice,
            "A",
            [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", false)]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("указан верный ответ"));
    }

    [Test]
    public void ReplaceContent_AllowsOrderSteps()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var first = Choice.Create(Guid.NewGuid(), "Select the sky", false);
        var second = Choice.Create(Guid.NewGuid(), "Choose the sky layer", false);
        var third = Choice.Create(Guid.NewGuid(), "Choose Invert", false);
        var question = Question.Create(
            Guid.NewGuid(),
            "Put the steps in order.",
            QuestionType.Order,
            string.Empty,
            [first, second, third]);

        quiz.ReplaceContent("Layers", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(quiz.Questions[0].Choices, Has.Count.EqualTo(3));
        Assert.That(quiz.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
        Assert.That(quiz.Questions[0].AcceptedAnswer, Is.Empty);
    }

    [Test]
    public void ReplaceContent_AllowsOrderWithFewerThanThreeSteps()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Put the steps in order.",
            QuestionType.Order,
            string.Empty,
            [Choice.Create(Guid.NewGuid(), "First", false), Choice.Create(Guid.NewGuid(), "Second", false)]);

        quiz.ReplaceContent("Title", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(quiz.EvaluateReadiness().Select(issue => issue.Message), Has.Some.Contain("не меньше 3 шагов"));
    }

    [Test]
    public void ReplaceContent_RejectsCorrectChoiceOnOrder()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Put the steps in order.",
            QuestionType.Order,
            string.Empty,
            [
                Choice.Create(Guid.NewGuid(), "First", true),
                Choice.Create(Guid.NewGuid(), "Second", false),
                Choice.Create(Guid.NewGuid(), "Third", false)
            ]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("отмечен верный вариант"));
    }

    [Test]
    public void ReplaceContent_RejectsAcceptedAnswerOnOrder()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Put the steps in order.",
            QuestionType.Order,
            "First",
            [
                Choice.Create(Guid.NewGuid(), "First", false),
                Choice.Create(Guid.NewGuid(), "Second", false),
                Choice.Create(Guid.NewGuid(), "Third", false)
            ]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("указан верный ответ"));
    }

    [Test]
    public void ReplaceContent_ChangesTypeToOpenTextInPlace()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var questionId = Guid.NewGuid();
        var first = Question.Create(
            questionId,
            "Pick one",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", false)]);
        quiz.ReplaceContent("Title", [first], time.UtcNow);
        var originalQuestion = quiz.Questions[0];

        var updated = Question.Create(
            questionId,
            "Capital of France?",
            QuestionType.OpenText,
            "Paris",
            []);
        quiz.ReplaceContent("Title", [updated], time.UtcNow.AddMinutes(1));

        Assert.That(quiz.Questions[0], Is.SameAs(originalQuestion));
        Assert.That(quiz.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(quiz.Questions[0].Prompt, Is.EqualTo("Capital of France?"));
        Assert.That(quiz.Questions[0].AcceptedAnswer, Is.EqualTo("Paris"));
        Assert.That(quiz.Questions[0].Choices, Is.Empty);
    }

    [Test]
    public void ReplaceContent_AllowsMatchingPairs()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = MatchingQuestion(
            "Match each term to its meaning.",
            ("photosynthesis", "plants make food from light"),
            ("respiration", "cells release energy"),
            ("transpiration", "water leaves the plant"));

        quiz.ReplaceContent("Biology", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Type, Is.EqualTo(QuestionType.Matching));
        Assert.That(quiz.Questions[0].Choices, Has.Count.EqualTo(3));
        Assert.That(quiz.Questions[0].Choices[0].Text, Is.EqualTo("photosynthesis"));
        Assert.That(quiz.Questions[0].Choices[0].Match, Is.EqualTo("plants make food from light"));
        Assert.That(quiz.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
        Assert.That(quiz.Questions[0].AcceptedAnswer, Is.Empty);
    }

    [Test]
    public void ReplaceContent_AllowsMatchingWithFewerThanThreePairs()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = MatchingQuestion(
            "Match each term to its meaning.",
            ("photosynthesis", "plants make food from light"),
            ("respiration", "cells release energy"));

        quiz.ReplaceContent("Title", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(quiz.EvaluateReadiness().Select(issue => issue.Message), Has.Some.Contain("не меньше 3 пар"));
    }

    [Test]
    public void ReplaceContent_AllowsMatchingWithSixPairs_Ready()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = MatchingQuestion(
            "Match each term to its meaning.",
            ("one", "1"),
            ("two", "2"),
            ("three", "3"),
            ("four", "4"),
            ("five", "5"),
            ("six", "6"));

        quiz.ReplaceContent("Title", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Choices, Has.Count.EqualTo(6));
        Assert.That(quiz.EvaluateReadiness(), Is.Empty);
    }

    [Test]
    public void ReplaceContent_AllowsMatchingWithSevenPairs_NotReady()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = MatchingQuestion(
            "Match each term to its meaning.",
            ("one", "1"),
            ("two", "2"),
            ("three", "3"),
            ("four", "4"),
            ("five", "5"),
            ("six", "6"),
            ("seven", "7"));

        quiz.ReplaceContent("Title", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Choices, Has.Count.EqualTo(7));
        Assert.That(
            quiz.EvaluateReadiness().Select(issue => issue.Message),
            Has.Some.Contain($"не больше {QuizLimits.MaxMatchingPairs} пар"));
    }

    [Test]
    public void ReplaceContent_RejectsTooManyQuestions()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var questions = Enumerable
            .Range(0, QuizLimits.MaxQuestionsPerQuiz + 1)
            .Select(_ => Question.Create(
                Guid.NewGuid(),
                "Prompt?",
                QuestionType.OpenText,
                "x",
                []))
            .ToList();

        var ex = Assert.Throws<InvalidQuizException>(() =>
            quiz.ReplaceContent("Title", questions, time.UtcNow));
        Assert.That(ex!.Message, Does.Contain($"{QuizLimits.MaxQuestionsPerQuiz}"));
    }

    [Test]
    public void ReplaceContent_RejectsTooManyChoices()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var choices = Enumerable
            .Range(0, QuizLimits.MaxChoicesPerQuestion + 1)
            .Select(i => Choice.Create(Guid.NewGuid(), $"c{i}", i == 0))
            .ToList();
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick one",
            QuestionType.SingleChoice,
            string.Empty,
            choices);

        var ex = Assert.Throws<InvalidQuizException>(() =>
            quiz.ReplaceContent("Title", [question], time.UtcNow));
        Assert.That(ex!.Message, Does.Contain($"{QuizLimits.MaxChoicesPerQuestion}"));
    }

    [Test]
    public void ReplaceContent_RejectsCorrectChoiceOnMatching()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Match each term to its meaning.",
            QuestionType.Matching,
            string.Empty,
            [
                Choice.Create(Guid.NewGuid(), "photosynthesis", true, "plants make food from light"),
                Choice.Create(Guid.NewGuid(), "respiration", false, "cells release energy"),
                Choice.Create(Guid.NewGuid(), "transpiration", false, "water leaves the plant")
            ]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("отмечен верный вариант"));
    }

    [Test]
    public void ReplaceContent_RejectsAcceptedAnswerOnMatching()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Match each term to its meaning.",
            QuestionType.Matching,
            "photosynthesis",
            [
                Choice.Create(Guid.NewGuid(), "photosynthesis", false, "plants make food from light"),
                Choice.Create(Guid.NewGuid(), "respiration", false, "cells release energy"),
                Choice.Create(Guid.NewGuid(), "transpiration", false, "water leaves the plant")
            ]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("указан верный ответ"));
    }

    [Test]
    public void ReplaceContent_AllowsEmptyMatchOnMatching()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Match each term to its meaning.",
            QuestionType.Matching,
            string.Empty,
            [
                Choice.Create(Guid.NewGuid(), "photosynthesis", false, "plants make food from light"),
                Choice.Create(Guid.NewGuid(), "respiration", false),
                Choice.Create(Guid.NewGuid(), "transpiration", false, "water leaves the plant")
            ]);

        quiz.ReplaceContent("Title", [question], time.UtcNow);

        Assert.That(quiz.Questions[0].Choices[1].Match, Is.Empty);
        Assert.That(quiz.EvaluateReadiness().Select(issue => issue.Message), Has.Some.Contain("нет значения"));
    }

    [Test]
    public void ReplaceContent_RejectsMatchOnSingleChoice()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick one",
            QuestionType.SingleChoice,
            string.Empty,
            [
                Choice.Create(Guid.NewGuid(), "A", true, "not for choice questions"),
                Choice.Create(Guid.NewGuid(), "B", false)
            ]);

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));

        Assert.That(ex!.Message, Does.Contain("указано соответствие"));
    }

    private static Question MatchingQuestion(string prompt, params (string Term, string Meaning)[] pairs)
    {
        return Question.Create(
            Guid.NewGuid(),
            prompt,
            QuestionType.Matching,
            string.Empty,
            pairs.Select(pair => Choice.Create(Guid.NewGuid(), pair.Term, false, pair.Meaning)).ToList());
    }
}
