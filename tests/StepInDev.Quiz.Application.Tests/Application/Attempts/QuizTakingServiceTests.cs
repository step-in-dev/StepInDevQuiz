using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizTakingServiceTests
{
    private static readonly string[] MatchingTerms =
    [
        "photosynthesis",
        "respiration",
        "transpiration"
    ];

    private static readonly string[] MatchingMeanings =
    [
        "plants make food from light",
        "cells release energy",
        "water leaves the plant"
    ];

    [Test]
    public async Task GetStudentDocument_StripsAnswerKeysAndMapsTypes()
    {
        var (service, code, id, singleId, multiId, openId, correctId, firstCorrectId, secondCorrectId, wrongId) =
            await SeedMixedQuiz();

        var document = await service.GetStudentDocument(code);

        Assert.That(document.Id, Is.EqualTo(id.ToString()));
        Assert.That(document.Title, Is.EqualTo("Classroom check"));
        Assert.That(document.TimeLimitMinutes, Is.Null);
        Assert.That(document.Questions, Has.Count.EqualTo(3));

        Assert.That(document.Questions[0].Id, Is.EqualTo(singleId.ToString()));
        Assert.That(document.Questions[0].Type, Is.EqualTo(QuizTakingService.SingleChoiceType));
        Assert.That(document.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(document.Questions[0].Choices[0].Id, Is.EqualTo(correctId.ToString()));
        Assert.That(document.Questions[0].Choices[0].Text, Is.EqualTo("4"));
        Assert.That(document.Questions[0].Choices[1].Id, Is.EqualTo(wrongId.ToString()));

        Assert.That(document.Questions[1].Id, Is.EqualTo(multiId.ToString()));
        Assert.That(document.Questions[1].Type, Is.EqualTo(QuizTakingService.MultipleChoiceType));
        Assert.That(document.Questions[1].Choices, Has.Count.EqualTo(3));
        Assert.That(document.Questions[1].Choices.Select(choice => choice.Id), Does.Contain(firstCorrectId.ToString()));
        Assert.That(document.Questions[1].Choices.Select(choice => choice.Id), Does.Contain(secondCorrectId.ToString()));

        Assert.That(document.Questions[2].Id, Is.EqualTo(openId.ToString()));
        Assert.That(document.Questions[2].Type, Is.EqualTo(QuizTakingService.OpenTextType));
        Assert.That(document.Questions[2].Choices, Is.Empty);

        var json = System.Text.Json.JsonSerializer.Serialize(document);
        Assert.That(json, Does.Not.Contain("IsCorrect"));
        Assert.That(json, Does.Not.Contain("isCorrect"));
        Assert.That(json, Does.Not.Contain("AcceptedAnswer"));
        Assert.That(json, Does.Not.Contain("acceptedAnswer"));
        Assert.That(json, Does.Not.Contain("Paris"));
    }

    [Test]
    public async Task GetStudentDocument_IncludesResolvedTimeLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var attemptService = new QuizAttemptService(repository, attempts, FakeQuizRunRepository.For(attempts), time);
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = new QuizTakingService(repository, new FakeQuizImageRepository(), attemptService);
        var id = await quizService.Create();
        await quizService.Save(new QuizContent(
            id,
            "Timed",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(Guid.NewGuid(), "Prompt", QuestionType.OpenText, "A", [])
            ],
            Mode: QuizMode.Control,
            TimeLimitMinutes: 20));
        var code = (await quizService.GetById(id)).Code;
        var opened = await attemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));

        var document = await taking.GetStudentDocument(code, opened.AttemptId);

        Assert.That(document.TimeLimitMinutes, Is.EqualTo(20));
        Assert.That(document.ForwardOnly, Is.True);
        Assert.That(document.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
        Assert.That(document.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task GetStudentDocument_IncludesQuestionShuffleAndPoints()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var attemptService = new QuizAttemptService(repository, attempts, FakeQuizRunRepository.For(attempts), time);
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = new QuizTakingService(repository, new FakeQuizImageRepository(), attemptService);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var id = await quizService.Create();
        await quizService.Save(new QuizContent(
            id,
            "Weighted",
            "AAAA2D",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(firstId, "Easy", QuestionType.OpenText, "A", [], Points: 1),
                new QuestionContent(secondId, "Hard", QuestionType.OpenText, "B", [], Points: 3)
            ],
            Mode: QuizMode.Control,
            QuestionShuffle: QuestionShuffle.ByPoints));
        var code = (await quizService.GetById(id)).Code;
        var opened = await attemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));

        var document = await taking.GetStudentDocument(code, opened.AttemptId);

        Assert.That(document.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
        Assert.That(document.Questions.Select(question => question.Id), Is.EqualTo(
            [firstId.ToString(), secondId.ToString()]));
        Assert.That(document.Questions.Select(question => question.Points), Is.EqualTo([1, 3]));
    }

    [Test]
    public async Task GetStudentDocument_PracticeMode_DisablesForwardOnly()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository, timeProvider: time);
        var id = await quizService.Create();
        await quizService.Save(new QuizContent(
            id,
            "Forward",
            "AAAA2C",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(Guid.NewGuid(), "Prompt", QuestionType.OpenText, "A", [])
            ],
            Mode: QuizMode.Practice));
        var code = (await quizService.GetById(id)).Code;

        var document = await taking.GetStudentDocument(code);

        Assert.That(document.ForwardOnly, Is.False);
        Assert.That(document.QuestionShuffle, Is.Null);
    }

    [Test]
    public async Task GetStudentDocument_EmptyTitle_UsesUntitled()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        await quizService.Save(new QuizContent(
            id,
            "  ",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Prompt",
                    QuestionType.OpenText,
                    "A",
                    [])
            ],
            Mode: QuizMode.Practice));
        var code = (await quizService.GetById(id)).Code;

        var document = await taking.GetStudentDocument(code);

        Assert.That(document.Title, Is.EqualTo(QuizTakingService.UntitledTitle));
    }

    [Test]
    public void GetStudentDocument_MissingCode_Throws()
    {
        var taking = CreateTaking(new FakeQuizRepository());

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => taking.GetStudentDocument("ZZZZZZ"));

        Assert.That(ex!.Code, Is.EqualTo("ZZZZZZ"));
    }

    [Test]
    public async Task GetStudentDocument_EmptyQuiz_ThrowsNotReady()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var code = (await quizService.GetById(id)).Code;

        var ex = Assert.ThrowsAsync<QuizNotReadyException>(() => taking.GetStudentDocument(code));

        Assert.That(ex!.QuizId, Is.EqualTo(id));
        Assert.That(ex.Issues.Select(issue => issue.Message), Has.Some.Contain("нет вопросов"));
    }

    [Test]
    public async Task GetStudentDocument_IncompleteQuestion_ThrowsNotReady()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        await quizService.Save(new QuizContent(
            id,
            "Quiz",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", false),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ])
            ]));
        var code = (await quizService.GetById(id)).Code;

        var ex = Assert.ThrowsAsync<QuizNotReadyException>(() => taking.GetStudentDocument(code));

        Assert.That(ex!.Issues.Select(issue => issue.Message), Has.Some.Contain("ровно один верный вариант"));
    }

    [Test]
    public async Task ExistsByCode_FindsCreatedQuiz_AndRejectsUnknown()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var content = await quizService.GetById(id);

        Assert.That(await taking.ExistsByCode(content.Code), Is.True);
        Assert.That(await taking.ExistsByCode(content.Code.ToLowerInvariant()), Is.True);
        Assert.That(await taking.ExistsByCode("ZZZZZZ"), Is.False);
        Assert.That(await taking.ExistsByCode("bad"), Is.False);
    }

    [Test]
    public async Task GetStudentDocument_ShufflesOrderStepsAwayFromStoredOrder()
    {
        var (taking, code, _, questionId, firstId, secondId, thirdId) = await SeedOrderQuiz();

        var document = await taking.GetStudentDocument(code);

        Assert.That(document.Questions, Has.Count.EqualTo(1));
        Assert.That(document.Questions[0].Id, Is.EqualTo(questionId.ToString()));
        Assert.That(document.Questions[0].Type, Is.EqualTo(QuizTakingService.OrderType));
        var served = document.Questions[0].Choices.Select(choice => choice.Id).ToList();
        var stored = new[] { firstId.ToString(), secondId.ToString(), thirdId.ToString() };
        Assert.That(served, Is.EquivalentTo(stored));
        Assert.That(served, Is.Not.EqualTo(stored));
        var json = System.Text.Json.JsonSerializer.Serialize(document);
        Assert.That(json, Does.Not.Contain("IsCorrect"));
        Assert.That(json, Does.Not.Contain("isCorrect"));
    }

    [Test]
    public async Task Grade_ScoresAllThreeTypes()
    {
        var (service, code, _, singleId, multiId, openId, correctId, firstCorrectId, secondCorrectId, _) =
            await SeedMixedQuiz();

        var grade = await service.Grade(
            code,
            new QuizSubmission(
            [
                new SubmittedAnswer(singleId, [correctId], null),
                new SubmittedAnswer(multiId, [secondCorrectId, firstCorrectId], null),
                new SubmittedAnswer(openId, null, "  paris ")
            ]));

        Assert.That(grade.Correct, Is.EqualTo(3));
        Assert.That(grade.Total, Is.EqualTo(3));
        Assert.That(grade.Questions.Select(item => item.IsCorrect), Is.All.True);
        Assert.That(grade.Questions.Select(item => item.QuestionId), Is.EqualTo(new[] { singleId, multiId, openId }));
    }

    [Test]
    public async Task Grade_WeightsScoreByQuestionPoints()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var easyId = Guid.NewGuid();
        var hardId = Guid.NewGuid();
        var easyCorrectId = Guid.NewGuid();
        var hardCorrectId = Guid.NewGuid();

        await quizService.Save(new QuizContent(
            id,
            "Weighted",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    easyId,
                    "Easy?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(easyCorrectId, "Yes", true),
                        new ChoiceContent(Guid.NewGuid(), "No", false)
                    ],
                    1),
                new QuestionContent(
                    hardId,
                    "Hard?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(hardCorrectId, "Yes", true),
                        new ChoiceContent(Guid.NewGuid(), "No", false)
                    ],
                    5)
            ],
            Mode: QuizMode.Practice));
        var code = (await quizService.GetById(id)).Code;

        var grade = await taking.Grade(
            code,
            new QuizSubmission(
            [
                new SubmittedAnswer(easyId, [Guid.NewGuid()], null),
                new SubmittedAnswer(hardId, [hardCorrectId], null)
            ]));

        Assert.That(grade.Correct, Is.EqualTo(5));
        Assert.That(grade.Total, Is.EqualTo(6));
        Assert.That(grade.Questions.Single(item => item.QuestionId == easyId).IsCorrect, Is.False);
        Assert.That(grade.Questions.Single(item => item.QuestionId == hardId).IsCorrect, Is.True);
    }

    [Test]
    public async Task Grade_WrongAndMissingAnswers_CountAsIncorrect()
    {
        var (service, code, _, singleId, multiId, openId, _, firstCorrectId, _, wrongId) =
            await SeedMixedQuiz();

        var grade = await service.Grade(
            code,
            new QuizSubmission(
            [
                new SubmittedAnswer(singleId, [wrongId], null),
                new SubmittedAnswer(multiId, [firstCorrectId], null),
                new SubmittedAnswer(openId, null, "Lyon")
            ]));

        Assert.That(grade.Correct, Is.EqualTo(0));
        Assert.That(grade.Total, Is.EqualTo(3));
        Assert.That(grade.Questions.Single(item => item.QuestionId == singleId).IsCorrect, Is.False);
        Assert.That(grade.Questions.Single(item => item.QuestionId == multiId).IsCorrect, Is.False);
        Assert.That(grade.Questions.Single(item => item.QuestionId == openId).IsCorrect, Is.False);
    }

    [Test]
    public async Task Grade_OpenText_IsCaseInsensitiveAndTrimmed()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var questionId = Guid.NewGuid();
        await quizService.Save(new QuizContent(
            id,
            "Geography",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital of France?", QuestionType.OpenText, " Paris", [])
            ],
            Mode: QuizMode.Practice));
        var code = (await quizService.GetById(id)).Code;

        var grade = await taking.Grade(code, new QuizSubmission([new SubmittedAnswer(questionId, null, "PARIS")]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task Grade_MultipleChoiceWithoutCorrectChoice_ThrowsNotReady()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var questionId = Guid.NewGuid();
        await quizService.Save(new QuizContent(
            id,
            "None",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Pick none",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", false),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ])
            ]));
        var code = (await quizService.GetById(id)).Code;

        var ex = Assert.ThrowsAsync<QuizNotReadyException>(() => taking.Grade(code, new QuizSubmission([])));

        Assert.That(ex!.Issues.Select(issue => issue.Message), Has.Some.Contain("не отмечен верный вариант"));
    }

    [Test]
    public async Task Grade_UnansweredSingleChoiceAndOpenText_AreIncorrect()
    {
        var (service, code, _, _, _, _, _, _, _, _) = await SeedMixedQuiz();

        var grade = await service.Grade(code, new QuizSubmission([]));

        Assert.That(grade.Correct, Is.EqualTo(0));
        Assert.That(grade.Total, Is.EqualTo(3));
        Assert.That(grade.Questions.Select(item => item.IsCorrect), Is.All.False);
    }

    [Test]
    public async Task Grade_Order_AcceptsStoredSequence()
    {
        var (taking, code, _, questionId, firstId, secondId, thirdId) = await SeedOrderQuiz();

        var grade = await taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId, thirdId], null)]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task Grade_Order_RejectsWrongPermutationAndMissing()
    {
        var (taking, code, _, questionId, firstId, secondId, thirdId) = await SeedOrderQuiz();

        var wrong = await taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [secondId, firstId, thirdId], null)]));
        var partial = await taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId], null)]));
        var missing = await taking.Grade(code, new QuizSubmission([]));

        Assert.That(wrong.Questions[0].IsCorrect, Is.False);
        Assert.That(partial.Questions[0].IsCorrect, Is.False);
        Assert.That(missing.Questions[0].IsCorrect, Is.False);
    }

    [Test]
    public async Task GetStudentDocument_ShufflesMatchingMeaningsAwayFromStoredOrder()
    {
        var (taking, code, _, questionId, firstId, secondId, thirdId) = await SeedMatchingQuiz();

        var document = await taking.GetStudentDocument(code);

        Assert.That(document.Questions, Has.Count.EqualTo(1));
        Assert.That(document.Questions[0].Id, Is.EqualTo(questionId.ToString()));
        Assert.That(document.Questions[0].Type, Is.EqualTo(QuizTakingService.MatchingType));
        Assert.That(document.Questions[0].Terms, Is.EqualTo(MatchingTerms));
        var served = document.Questions[0].Choices.Select(choice => choice.Id).ToList();
        var stored = new[] { firstId.ToString(), secondId.ToString(), thirdId.ToString() };
        Assert.That(served, Is.EquivalentTo(stored));
        Assert.That(served, Is.Not.EqualTo(stored));
        Assert.That(document.Questions[0].Choices.Select(choice => choice.Text), Is.EquivalentTo(MatchingMeanings));
        var json = System.Text.Json.JsonSerializer.Serialize(document);
        Assert.That(json, Does.Not.Contain("IsCorrect"));
        Assert.That(json, Does.Not.Contain("isCorrect"));
        Assert.That(json, Does.Not.Contain("\"Match\""));
        Assert.That(json, Does.Not.Contain("\"match\""));
    }

    [Test]
    public async Task Grade_Matching_AcceptsStoredSequence()
    {
        var (taking, code, _, questionId, firstId, secondId, thirdId) = await SeedMatchingQuiz();

        var grade = await taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId, thirdId], null)]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task Grade_Matching_RejectsWrongPermutationAndMissing()
    {
        var (taking, code, _, questionId, firstId, secondId, thirdId) = await SeedMatchingQuiz();

        var wrong = await taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [secondId, firstId, thirdId], null)]));
        var partial = await taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId], null)]));
        var missing = await taking.Grade(code, new QuizSubmission([]));

        Assert.That(wrong.Questions[0].IsCorrect, Is.False);
        Assert.That(partial.Questions[0].IsCorrect, Is.False);
        Assert.That(missing.Questions[0].IsCorrect, Is.False);
    }

    [TestCase(2, 2, 2, 0, 2)]
    [TestCase(2, 2, 1, 0, 1)]
    [TestCase(2, 2, 2, 1, 1)]
    [TestCase(2, 2, 1, 1, 0)]
    [TestCase(2, 2, 2, 2, 0)]
    [TestCase(2, 2, 0, 0, 0)]
    [TestCase(1, 2, 2, 0, 1)]
    [TestCase(1, 2, 1, 0, 0)]
    [TestCase(1, 2, 2, 1, 0)]
    [TestCase(3, 3, 2, 0, 2)]
    [TestCase(3, 3, 1, 0, 1)]
    [TestCase(3, 3, 3, 1, 2)]
    [TestCase(5, 3, 2, 0, 3)]
    [TestCase(5, 3, 1, 0, 1)]
    [TestCase(5, 3, 3, 1, 3)]
    [TestCase(2, 3, 2, 0, 1)]
    [TestCase(2, 3, 1, 0, 0)]
    [TestCase(3, 2, 1, 0, 1)]
    [TestCase(3, 1, 1, 0, 3)]
    [TestCase(3, 1, 1, 1, 0)]
    public async Task Grade_MultipleChoice_AwardsNetCorrectIntegerPoints(
        int points,
        int correctCount,
        int selectedCorrect,
        int selectedWrong,
        int expected)
    {
        var (taking, code, questionId, correctIds, wrongIds) =
            await SeedScoredMultipleChoice(points, correctCount, Math.Max(selectedWrong, 2));
        var selected = correctIds.Take(selectedCorrect).Concat(wrongIds.Take(selectedWrong)).ToList();
        var submission = selected.Count == 0
            ? new QuizSubmission([])
            : new QuizSubmission([new SubmittedAnswer(questionId, selected, null)]);

        var grade = await taking.Grade(code, submission);

        Assert.That(grade.Correct, Is.EqualTo(expected));
        Assert.That(grade.Total, Is.EqualTo(points));
        Assert.That(grade.Questions[0].IsCorrect, Is.EqualTo(expected == points));
        Assert.That(grade.Questions[0].EarnedPoints, Is.EqualTo(expected));
        Assert.That(grade.Questions[0].TotalPoints, Is.EqualTo(points));
    }

    [Test]
    public async Task Grade_MultipleChoice_DeduplicatesRepeatedChoiceIds()
    {
        var (taking, code, questionId, correctIds, _) = await SeedScoredMultipleChoice(2, 2, 2);

        var grade = await taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [correctIds[0], correctIds[0]], null)]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.False);
        Assert.That(grade.Questions[0].EarnedPoints, Is.EqualTo(1));
        Assert.That(grade.Questions[0].TotalPoints, Is.EqualTo(2));
    }

    [Test]
    public async Task Grade_MultipleChoice_CountsUnknownChoiceIdsAsWrong()
    {
        var (taking, code, questionId, correctIds, _) = await SeedScoredMultipleChoice(2, 2, 2);

        var grade = await taking.Grade(
            code,
            new QuizSubmission(
            [
                new SubmittedAnswer(questionId, [correctIds[0], correctIds[1], Guid.NewGuid()], null)
            ]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.False);
        Assert.That(grade.Questions[0].EarnedPoints, Is.EqualTo(1));
        Assert.That(grade.Questions[0].TotalPoints, Is.EqualTo(2));
    }

    [Test]
    public async Task SaveProgress_PersistsPartialMultipleChoicePoints()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var attemptService = new QuizAttemptService(repository, attempts, FakeQuizRunRepository.For(attempts), time);
        var quizService = new QuizService(
            repository,
            new FakeQuizImageRepository(),
            new FakeMarkScaleRepository(),
            new FakeNewQuizDefaultsStore(),
            time);
        var taking = new QuizTakingService(repository, new FakeQuizImageRepository(), attemptService);
        var seeded = await SeedScoredMultipleChoiceOn(
            quizService,
            time,
            points: 2,
            correctCount: 2,
            wrongCount: 2,
            mode: QuizMode.Control);
        var opened = await attemptService.CreateAttempt(seeded.Code, new CreateAttemptRequest("Ann"));

        await taking.SaveProgress(
            seeded.Code,
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectIds[0], seeded.CorrectIds[1], seeded.WrongIds[0]], null)],
                opened.AttemptId));

        var listed = await attemptService.ListByQuizId(seeded.QuizId);
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].Total, Is.EqualTo(2));

        var detail = await attemptService.GetDetail(opened.AttemptId);
        Assert.That(detail.GradeJson, Does.Contain("\"earnedPoints\":1"));
        Assert.That(detail.GradeJson, Does.Contain("\"totalPoints\":2"));
        Assert.That(detail.GradeJson, Does.Contain("\"isCorrect\":false"));
    }

    [Test]
    public async Task Grade_MatchingAndOrder_StayAllOrNothingWhenWeighted()
    {
        var (orderTaking, orderCode, _, orderQuestionId, firstId, secondId, _) =
            await SeedOrderQuiz(points: 3);
        var (matchingTaking, matchingCode, _, matchingQuestionId, matchFirst, matchSecond, matchThird) =
            await SeedMatchingQuiz(points: 3);

        var orderPartial = await orderTaking.Grade(
            orderCode,
            new QuizSubmission([new SubmittedAnswer(orderQuestionId, [firstId, secondId], null)]));
        var matchingPartial = await matchingTaking.Grade(
            matchingCode,
            new QuizSubmission(
            [
                new SubmittedAnswer(matchingQuestionId, [matchFirst, matchSecond], null)
            ]));
        var matchingWrong = await matchingTaking.Grade(
            matchingCode,
            new QuizSubmission(
            [
                new SubmittedAnswer(matchingQuestionId, [matchSecond, matchFirst, matchThird], null)
            ]));

        Assert.That(orderPartial.Correct, Is.EqualTo(0));
        Assert.That(orderPartial.Total, Is.EqualTo(3));
        Assert.That(orderPartial.Questions[0].IsCorrect, Is.False);
        Assert.That(orderPartial.Questions[0].EarnedPoints, Is.EqualTo(0));
        Assert.That(matchingPartial.Correct, Is.EqualTo(0));
        Assert.That(matchingPartial.Questions[0].EarnedPoints, Is.EqualTo(0));
        Assert.That(matchingWrong.Correct, Is.EqualTo(0));
        Assert.That(matchingWrong.Questions[0].EarnedPoints, Is.EqualTo(0));
    }

    [Test]
    public void Grade_MissingCode_Throws()
    {
        var taking = CreateTaking(new FakeQuizRepository());

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(
            () => taking.Grade("ZZZZZZ", new QuizSubmission([])));

        Assert.That(ex!.Code, Is.EqualTo("ZZZZZZ"));
    }

    [Test]
    public async Task RegenerateCode_ChangesLookupKey()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var before = await quizService.GetById(id);

        var regenerated = await quizService.RegenerateCode(id);

        Assert.That(regenerated, Is.Not.EqualTo(before.Code));
        Assert.That(await taking.ExistsByCode(before.Code), Is.False);
        Assert.That(await taking.ExistsByCode(regenerated), Is.True);
    }

    private static QuizTakingService CreateTaking(
        IQuizRepository repository,
        IQuizAttemptRepository? attempts = null,
        TimeProvider? timeProvider = null)
    {
        var time = timeProvider ?? new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var attemptService = new QuizAttemptService(
            repository,
            attempts ??= new FakeQuizAttemptRepository(),
            FakeQuizRunRepository.For(attempts), time);
        return new QuizTakingService(repository, new FakeQuizImageRepository(), attemptService);
    }

    private static async Task<(
        QuizTakingService Service,
        string Code,
        Guid QuizId,
        Guid SingleId,
        Guid MultiId,
        Guid OpenId,
        Guid CorrectId,
        Guid FirstCorrectId,
        Guid SecondCorrectId,
        Guid WrongId)> SeedMixedQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository, timeProvider: time);
        var id = await quizService.Create();
        var singleId = Guid.NewGuid();
        var multiId = Guid.NewGuid();
        var openId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var multiWrongId = Guid.NewGuid();

        await quizService.Save(new QuizContent(
            id,
            "Classroom check",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    singleId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(wrongId, "5", false)
                    ]),
                new QuestionContent(
                    multiId,
                    "Which are vowels?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(firstCorrectId, "A", true),
                        new ChoiceContent(secondCorrectId, "E", true),
                        new ChoiceContent(multiWrongId, "B", false)
                    ]),
                new QuestionContent(
                    openId,
                    "Capital of France?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(id);
        return (taking, content.Code, id, singleId, multiId, openId, correctId, firstCorrectId, secondCorrectId, wrongId);
    }

    private static async Task<(
        QuizTakingService Taking,
        string Code,
        Guid QuizId,
        Guid QuestionId,
        Guid FirstId,
        Guid SecondId,
        Guid ThirdId)> SeedOrderQuiz(int points = QuizLimits.DefaultQuestionPoints)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();

        await quizService.Save(new QuizContent(
            id,
            "Layers",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Put the steps in order.",
                    QuestionType.Order,
                    string.Empty,
                    [
                        new ChoiceContent(firstId, "Select the sky", false),
                        new ChoiceContent(secondId, "Choose the sky layer", false),
                        new ChoiceContent(thirdId, "Choose Invert", false)
                    ],
                    points)
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(id);
        return (taking, content.Code, id, questionId, firstId, secondId, thirdId);
    }

    private static async Task<(
        QuizTakingService Taking,
        string Code,
        Guid QuizId,
        Guid QuestionId,
        Guid FirstId,
        Guid SecondId,
        Guid ThirdId)> SeedMatchingQuiz(int points = QuizLimits.DefaultQuestionPoints)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = CreateTaking(repository);
        var id = await quizService.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();

        await quizService.Save(new QuizContent(
            id,
            "Biology",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Match each term to its meaning.",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new ChoiceContent(firstId, "photosynthesis", false, "plants make food from light"),
                        new ChoiceContent(secondId, "respiration", false, "cells release energy"),
                        new ChoiceContent(thirdId, "transpiration", false, "water leaves the plant")
                    ],
                    points)
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(id);
        return (taking, content.Code, id, questionId, firstId, secondId, thirdId);
    }

    private static async Task<(
        QuizTakingService Taking,
        string Code,
        Guid QuestionId,
        IReadOnlyList<Guid> CorrectIds,
        IReadOnlyList<Guid> WrongIds)> SeedScoredMultipleChoice(
        int points,
        int correctCount,
        int wrongCount,
        QuizMode mode = QuizMode.Practice)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var quizService = new QuizService(
            repository,
            new FakeQuizImageRepository(),
            new FakeMarkScaleRepository(),
            new FakeNewQuizDefaultsStore(),
            time);
        var taking = CreateTaking(repository, timeProvider: time);
        var seeded = await SeedScoredMultipleChoiceOn(
            quizService,
            time,
            points,
            correctCount,
            wrongCount,
            mode);
        return (taking, seeded.Code, seeded.QuestionId, seeded.CorrectIds, seeded.WrongIds);
    }

    private static async Task<(
        string Code,
        Guid QuizId,
        Guid QuestionId,
        IReadOnlyList<Guid> CorrectIds,
        IReadOnlyList<Guid> WrongIds)> SeedScoredMultipleChoiceOn(
        QuizService quizService,
        StubTimeProvider time,
        int points,
        int correctCount,
        int wrongCount,
        QuizMode mode)
    {
        var quizId = await quizService.Create();
        var questionId = Guid.NewGuid();
        var correctIds = Enumerable.Range(0, correctCount).Select(_ => Guid.NewGuid()).ToList();
        var wrongIds = Enumerable.Range(0, wrongCount).Select(_ => Guid.NewGuid()).ToList();
        var choices = correctIds
            .Select((choiceId, index) => new ChoiceContent(choiceId, $"C{index}", true))
            .Concat(wrongIds.Select((choiceId, index) => new ChoiceContent(choiceId, $"W{index}", false)))
            .ToList();

        await quizService.Save(new QuizContent(
            quizId,
            "Multi",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Pick the correct options.",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    choices,
                    points)
            ],
            Mode: mode));

        var content = await quizService.GetById(quizId);
        return (content.Code, quizId, questionId, correctIds, wrongIds);
    }
}
