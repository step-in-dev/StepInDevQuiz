using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptAnswersOverrideTests
{
    [Test]
    public async Task Accept_ShowsPromoteBannerWhenOthersMatch()
    {
        var questionId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var quizId = Guid.NewGuid();
        var detail = Detail(attemptId, questionId, "Lyon", isCorrect: false);
        var overrideCalls = 0;
        var actions = new AttemptAnswerActions(
            quizId,
            (_, _, _, _) =>
            {
                overrideCalls++;
                return Task.FromResult(new QuizAttemptRegradeResult(1, 1, 2));
            },
            (_, _, _, _) => Task.FromResult(new AcceptOpenTextKeyResult(false, null, 0)),
            null,
            null);
        var vm = new QuizAttemptAnswersViewModel(
            attemptId,
            "Ann",
            QuizAttemptStatus.Submitted,
            0,
            1,
            DateTimeOffset.UtcNow,
            (_, _) => Task.FromResult(detail),
            actions: actions);
        await vm.LoadSnapshotAsync();

        Assert.That(vm.Items[0].CanOverride, Is.True);
        Assert.That(vm.Items[0].ShowAccept, Is.True);
        await vm.Items[0].AcceptCommand.ExecuteAsync(null);

        Assert.That(overrideCalls, Is.EqualTo(1));
        Assert.That(vm.Items[0].ShowPromoteBanner, Is.True);
        Assert.That(vm.Items[0].PromoteBannerText, Does.Contain("2 учеников"));
        Assert.That(vm.Items[0].PromoteButtonText, Does.Contain("пересчитать (3)"));
    }

    [Test]
    public async Task QuietPromote_AddsToKeyAndMergesEditor()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        var attemptId = Guid.NewGuid();
        var detail = Detail(attemptId, question.Id, "Paris", isCorrect: false);
        var accepted = 0;
        var actions = new AttemptAnswerActions(
            host.Editor.Id,
            (_, _, _, _) => Task.FromResult(new QuizAttemptRegradeResult(0, 1, 0)),
            (_, _, answer, _) =>
            {
                accepted++;
                Assert.That(answer, Is.EqualTo("Paris"));
                return Task.FromResult(new AcceptOpenTextKeyResult(true, null, 1));
            },
            (questionId, answer) => host.Editor.TryMergePromotedOpenTextAnswer(questionId, answer),
            null);
        var vm = new QuizAttemptAnswersViewModel(
            attemptId,
            "Ann",
            QuizAttemptStatus.Submitted,
            0,
            1,
            DateTimeOffset.UtcNow,
            (_, _) => Task.FromResult(detail),
            actions: actions);
        await vm.LoadSnapshotAsync();

        Assert.That(vm.Items[0].ShowQuietPromoteLink, Is.True);
        await vm.Items[0].PromoteToQuizKeyCommand.ExecuteAsync(null);

        Assert.That(accepted, Is.EqualTo(1));
        Assert.That(question.OpenText.AdditionalAnswers.Select(item => item.Text), Does.Contain("Paris"));
    }

    [Test]
    public async Task MultiPoint_AppliesSelectedScore()
    {
        var questionId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        int? awarded = null;
        var detail = Detail(attemptId, questionId, "Lyon", isCorrect: false, points: 3);
        var actions = new AttemptAnswerActions(
            Guid.NewGuid(),
            (_, _, points, _) =>
            {
                awarded = points;
                return Task.FromResult(new QuizAttemptRegradeResult(points ?? 0, 3, 0));
            },
            (_, _, _, _) => Task.FromResult(new AcceptOpenTextKeyResult(false, null, 0)),
            null,
            null);
        var vm = new QuizAttemptAnswersViewModel(
            attemptId,
            "Ann",
            QuizAttemptStatus.Submitted,
            0,
            3,
            DateTimeOffset.UtcNow,
            (_, _) => Task.FromResult(detail),
            actions: actions);
        await vm.LoadSnapshotAsync();

        Assert.That(vm.Items[0].ShowPointsPicker, Is.True);
        vm.Items[0].SelectedPoints = 2;
        await vm.Items[0].ApplySelectedPointsCommand.ExecuteAsync(null);
        Assert.That(awarded, Is.EqualTo(2));
    }

    [Test]
    public async Task CorrectAnswer_HidesAcceptAndQuietPromote()
    {
        var questionId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var vm = new QuizAttemptAnswersViewModel(
            attemptId,
            "Ann",
            QuizAttemptStatus.Submitted,
            1,
            1,
            DateTimeOffset.UtcNow,
            (_, _) => Task.FromResult(Detail(attemptId, questionId, "Paris", isCorrect: true)),
            actions: UnusedActions());
        await vm.LoadSnapshotAsync();

        Assert.That(vm.Items[0].ShowAccept, Is.False);
        Assert.That(vm.Items[0].ShowQuietPromoteLink, Is.False);
        Assert.That(vm.Items[0].ShowPromoteBanner, Is.False);
    }

    [Test]
    public async Task NumericGarbage_HidesPromote()
    {
        var questionId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var vm = new QuizAttemptAnswersViewModel(
            attemptId,
            "Ann",
            QuizAttemptStatus.Submitted,
            0,
            1,
            DateTimeOffset.UtcNow,
            (_, _) => Task.FromResult(
                Detail(
                    attemptId,
                    questionId,
                    "42 см",
                    isCorrect: false,
                    rule: new OpenTextRule(OpenTextMode.Numeric))),
            actions: UnusedActions());
        await vm.LoadSnapshotAsync();

        Assert.That(vm.Items[0].ShowAccept, Is.True);
        Assert.That(vm.Items[0].ShowQuietPromoteLink, Is.False);
    }

    [Test]
    public async Task Promote_DismissesBannerAfterReload()
    {
        var questionId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var detail = Detail(attemptId, questionId, "Lyon", isCorrect: false);
        var actions = new AttemptAnswerActions(
            Guid.NewGuid(),
            (_, _, _, _) => Task.FromResult(new QuizAttemptRegradeResult(1, 1, 2)),
            (_, _, _, _) => Task.FromResult(new AcceptOpenTextKeyResult(true, null, 1)),
            null,
            null);
        var vm = new QuizAttemptAnswersViewModel(
            attemptId,
            "Ann",
            QuizAttemptStatus.Submitted,
            0,
            1,
            DateTimeOffset.UtcNow,
            (_, _) => Task.FromResult(detail),
            actions: actions);
        await vm.LoadSnapshotAsync();
        await vm.Items[0].AcceptCommand.ExecuteAsync(null);
        Assert.That(vm.Items[0].ShowPromoteBanner, Is.True);

        await vm.Items[0].PromoteToQuizKeyCommand.ExecuteAsync(null);
        Assert.That(vm.Items[0].ShowPromoteBanner, Is.False);
        Assert.That(vm.Items[0].ShowQuietPromoteLink, Is.True);
    }

    [Test]
    public async Task Revert_DoesNotShowPromoteBanner()
    {
        var questionId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var detail = Detail(attemptId, questionId, "Lyon", isCorrect: false);
        var actions = new AttemptAnswerActions(
            Guid.NewGuid(),
            (_, _, points, _) => Task.FromResult(
                new QuizAttemptRegradeResult(points ?? 0, 1, points == 1 ? 2 : 0)),
            (_, _, _, _) => Task.FromResult(new AcceptOpenTextKeyResult(false, null, 0)),
            null,
            null);
        var vm = new QuizAttemptAnswersViewModel(
            attemptId,
            "Ann",
            QuizAttemptStatus.Submitted,
            0,
            1,
            DateTimeOffset.UtcNow,
            (_, _) => Task.FromResult(detail),
            actions: actions);
        await vm.LoadSnapshotAsync();
        await vm.Items[0].AcceptCommand.ExecuteAsync(null);
        Assert.That(vm.Items[0].ShowPromoteBanner, Is.True);

        await vm.Items[0].RevertCommand.ExecuteAsync(null);
        Assert.That(vm.Items[0].ShowPromoteBanner, Is.False);
    }

    private static AttemptAnswerActions UnusedActions() =>
        new(
            Guid.NewGuid(),
            (_, _, _, _) => Task.FromResult(new QuizAttemptRegradeResult(0, 1, 0)),
            (_, _, _, _) => Task.FromResult(new AcceptOpenTextKeyResult(false, null, 0)),
            null,
            null);

    private static QuizAttemptDetail Detail(
        Guid attemptId,
        Guid questionId,
        string answerText,
        bool isCorrect,
        int points = 1,
        OpenTextRule? rule = null,
        bool isManualOverride = false)
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [],
                    points,
                    rule)
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, answerText)]);
        var grade = new QuizGrade(
            isCorrect ? points : 0,
            points,
            [
                new QuestionGrade(
                    questionId,
                    isCorrect,
                    isCorrect ? points : 0,
                    points,
                    isManualOverride ? true : null)
            ]);
        return new QuizAttemptDetail(
            attemptId,
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));
    }
}
