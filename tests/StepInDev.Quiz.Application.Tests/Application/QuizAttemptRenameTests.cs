using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptRenameTests
{
    [Test]
    public async Task RenameAttempt_UpdatesOpenedAndSubmittedAttemptsAndTrims()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var service = new QuizAttemptService(quizzes, attempts, new FakeQuizRunRepository(attempts), time);

        var quiz = await CreateReadyQuizAsync(quizzes, time);

        var opened = QuizAttempt.Open(quiz.Id, "Иванов", time.UtcNow);
        var submitted = QuizAttempt.Open(quiz.Id, "Петров", time.UtcNow.AddMinutes(1));
        submitted.Submit(new QuizAttemptProgress(1, 1, "{}", "{}", "{}", time.UtcNow.AddMinutes(2)));
        await attempts.Add(opened);
        await attempts.Add(submitted);

        await service.RenameAttempt(opened.Id, "  Иванов Иван  ");
        await service.RenameAttempt(submitted.Id, "  Петров Пётр  ");

        var list = await service.ListByQuizId(quiz.Id);
        Assert.That(list.Single(item => item.Id == opened.Id).FullName, Is.EqualTo("Иванов Иван"));
        Assert.That(list.Single(item => item.Id == submitted.Id).FullName, Is.EqualTo("Петров Пётр"));
    }

    [Test]
    public void RenameAttempt_RejectsBlankName()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var service = new QuizAttemptService(new FakeQuizRepository(), new FakeQuizAttemptRepository(), new FakeQuizRunRepository(), time);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await service.RenameAttempt(Guid.NewGuid(), "   "));

        Assert.That(ex!.Message, Is.EqualTo("Укажите ФИО."));
    }

    [Test]
    public void RenameAttempt_RejectsNameOverMaxLength()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var service = new QuizAttemptService(new FakeQuizRepository(), new FakeQuizAttemptRepository(), new FakeQuizRunRepository(), time);
        var oversized = new string('А', QuizAttemptLimits.FullNameMaxLength + 1);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await service.RenameAttempt(Guid.NewGuid(), oversized));

        Assert.That(
            ex!.Message,
            Is.EqualTo($"ФИО не длиннее {QuizAttemptLimits.FullNameMaxLength} символов."));
    }

    [Test]
    public void RenameAttempt_WhenMissing_ThrowsInvalid()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var service = new QuizAttemptService(new FakeQuizRepository(), new FakeQuizAttemptRepository(), new FakeQuizRunRepository(), time);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await service.RenameAttempt(Guid.NewGuid(), "Иванов Иван"));

        Assert.That(ex!.Message, Is.EqualTo("Попытка не найдена."));
    }

    [Test]
    public async Task RenameAttempt_WhileOpened_PreservedAfterSaveProgressAndGrade()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var attemptService = new QuizAttemptService(quizzes, attempts, new FakeQuizRunRepository(attempts), time);
        var takingService = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var quiz = await CreateReadyQuizAsync(quizzes, time);

        var created = await attemptService.CreateAttempt(
            quiz.Code,
            new CreateAttemptRequest("Иван"));

        await attemptService.RenameAttempt(created.AttemptId, "Иванов Иван");

        var question = quiz.Questions[0];
        var correctChoiceId = question.Choices.First(choice => choice.IsCorrect).Id;
        var submission = new QuizSubmission(
            [new SubmittedAnswer(question.Id, [correctChoiceId], null)],
            AttemptId: created.AttemptId,
            FullName: "Иван");

        await takingService.SaveProgress(quiz.Code, submission);
        await takingService.Grade(quiz.Code, submission);

        var list = await attemptService.ListByQuizId(quiz.Id);
        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].FullName, Is.EqualTo("Иванов Иван"));
        Assert.That(list[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
    }

    private static async Task<QuizAggregate> CreateReadyQuizAsync(
        FakeQuizRepository quizzes,
        StubTimeProvider time)
    {
        var quizService = new QuizService(
            quizzes,
            new FakeQuizImageRepository(),
            new FakeMarkScaleRepository(),
            new FakeNewQuizDefaultsStore(),
            time);
        var quizId = await quizService.Create();
        var questionId = Guid.NewGuid();
        await quizService.Save(new QuizContent(
            quizId,
            "Тест",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "4", true),
                        new ChoiceContent(Guid.NewGuid(), "5", false)
                    ],
                    1)
            ],
            Mode: QuizMode.Control));
        return (await quizzes.GetById(quizId))!;
    }
}
