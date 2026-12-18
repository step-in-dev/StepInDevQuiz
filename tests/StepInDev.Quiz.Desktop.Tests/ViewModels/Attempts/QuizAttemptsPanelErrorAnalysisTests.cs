using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptsPanelErrorAnalysisTests
{
    [Test]
    public async Task OpenClassDiscussionCommand_BuildsUrlForQuiz()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);

        Guid? capturedQuiz = null;
        Guid? capturedQuestion = null;
        var capturedHardest = false;
        string? launched = null;
        panel.BuildReviewUrlAsync = (id, question, hardest) =>
        {
            capturedQuiz = id;
            capturedQuestion = question;
            capturedHardest = hardest;
            return Task.FromResult($"http://127.0.0.1:9/review/{id:D}?token=t");
        };
        panel.LaunchReviewUrlAsync = url =>
        {
            launched = url;
            return Task.CompletedTask;
        };

        await panel.OpenClassDiscussionCommand.ExecuteAsync(null);

        Assert.That(capturedQuiz, Is.EqualTo(quiz.Id));
        Assert.That(capturedQuestion, Is.Null);
        Assert.That(capturedHardest, Is.False);
        Assert.That(launched, Does.Contain(quiz.Id.ToString("D")));
    }

    [Test]
    public async Task ShowErrorAnalysis_LoadsReportLazilyThenSkipsUnchangedRevision()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts, analytics: analytics);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);
        Assert.That(analytics.GetReportCount, Is.EqualTo(0));

        panel.ShowErrorAnalysisViewCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);
        Assert.That(analytics.GetReportCount, Is.EqualTo(1));

        var syncs = panel.AttemptSyncCount;
        panel.RefreshNow();
        await AttemptsPanelTestHost.WaitForAsync(() => panel.AttemptSyncCount > syncs);
        Assert.That(analytics.GetReportCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SwitchingToControlQuizWithNoAttempts_UnsticksErrorAnalysisLoading()
    {
        var withAttempts = QuizContentFixtures.SingleChoiceQuiz();
        var emptyQuiz = QuizContentFixtures.EmptyQuiz("Пустой") with { Code = "BBBB3C" };
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(withAttempts.Id, new QuizAnalyticsReport(
            withAttempts.Id,
            withAttempts.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    withAttempts.Questions[0].Id,
                    1,
                    withAttempts.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(withAttempts.Code, QuizMode.Control);
        attempts.SetQuizMode(emptyQuiz.Code, QuizMode.Control);
        attempts.Seed(withAttempts.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts, analytics: analytics);

        host.Attach(withAttempts);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);
        panel.ShowErrorAnalysisViewCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);

        host.Attach(emptyQuiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.ErrorAnalysis.ShowEmptyState);

        Assert.That(panel.ErrorAnalysis.IsLoading, Is.False);
        Assert.That(panel.ErrorAnalysis.ShowLoading, Is.False);
        Assert.That(
            panel.ErrorAnalysis.EmptyMessage,
            Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
        Assert.That(analytics.GetReportCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SwitchingToPracticeQuiz_ClearsErrorAnalysisLoading()
    {
        var withAttempts = QuizContentFixtures.SingleChoiceQuiz();
        var practiceQuiz = QuizContentFixtures.EmptyQuiz("Практика") with
        {
            Code = "DDDD5E",
            Mode = QuizMode.Practice
        };
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(withAttempts.Id, new QuizAnalyticsReport(
            withAttempts.Id,
            withAttempts.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    withAttempts.Questions[0].Id,
                    1,
                    withAttempts.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(withAttempts.Code, QuizMode.Control);
        attempts.SetQuizMode(practiceQuiz.Code, QuizMode.Practice);
        attempts.Seed(withAttempts.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts, analytics: analytics);

        host.Attach(withAttempts);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);
        panel.ShowErrorAnalysisViewCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);

        host.Attach(practiceQuiz);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage
            && panel.ErrorAnalysis.ShowEmptyState);

        Assert.That(panel.ErrorAnalysis.IsLoading, Is.False);
        Assert.That(panel.ErrorAnalysis.ShowLoading, Is.False);
        Assert.That(
            panel.ErrorAnalysis.EmptyMessage,
            Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
    }

    [Test]
    public async Task NotifyQuizContentChanged_ReloadsErrorAnalysisWhileAttemptsUnchanged()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts, analytics: analytics);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);
        panel.ShowErrorAnalysisViewCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);
        Assert.That(analytics.GetReportCount, Is.EqualTo(1));

        panel.NotifyQuizContentChanged();
        await AttemptsPanelTestHost.WaitForAsync(() => analytics.GetReportCount == 2);
    }

    [Test]
    public async Task OpenClassDiscussionCommand_ShowsNotifierErrorOnStudentsTab()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);
        panel.BuildReviewUrlAsync = (_, _, _) =>
            throw new InvalidOperationException("порт занят");

        await panel.OpenClassDiscussionCommand.ExecuteAsync(null);

        Assert.That(panel.ShowErrorAnalysis, Is.False);
        Assert.That(host.Notifier.Errors.Single(), Does.Contain("порт занят"));
    }

    [Test]
    public async Task DiscussQuestion_BuildsUrlWithQuestionAndHardestSort()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    0,
                    1,
                    0,
                    0)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 0,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts, analytics: analytics);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);
        panel.ShowErrorAnalysisViewCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);
        panel.ErrorAnalysis.SortHardestFirst = true;

        Guid? capturedQuestion = null;
        var capturedHardest = false;
        string? launched = null;
        panel.BuildReviewUrlAsync = (_, question, hardest) =>
        {
            capturedQuestion = question;
            capturedHardest = hardest;
            return Task.FromResult($"http://127.0.0.1:9/review/{quiz.Id:D}?token=t&question={question:D}&sort=hardest");
        };
        panel.LaunchReviewUrlAsync = url =>
        {
            launched = url;
            return Task.CompletedTask;
        };

        panel.ErrorAnalysis.Questions[0].DiscussCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => launched is not null);

        Assert.That(capturedQuestion, Is.EqualTo(quiz.Questions[0].Id));
        Assert.That(capturedHardest, Is.True);
        Assert.That(launched, Does.Contain($"question={quiz.Questions[0].Id:D}"));
        Assert.That(launched, Does.Contain("sort=hardest"));
    }

    [Test]
    public async Task DiscussQuestion_LaunchFailure_KeepsLoadedErrorAnalysis()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    0,
                    1,
                    0,
                    0)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 0,
            Total: 1));

        await using var host = new AttemptsPanelTestHost(attempts: attempts, analytics: analytics);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.HasSubmittedAttempts);
        panel.ShowErrorAnalysisViewCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);

        panel.BuildReviewUrlAsync = (_, _, _) =>
            Task.FromResult($"http://127.0.0.1:9/review/{quiz.Id:D}?token=t");
        panel.LaunchReviewUrlAsync = _ => throw new InvalidOperationException("браузер недоступен");
        panel.ErrorAnalysis.Questions[0].DiscussCommand.Execute(null);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Notifier.Errors.Any());

        Assert.That(panel.ErrorAnalysis.HasQuestions, Is.True);
        Assert.That(panel.ErrorAnalysis.HasError, Is.False);
        Assert.That(panel.ErrorAnalysis.Questions, Has.Count.EqualTo(1));
        Assert.That(host.Notifier.Errors.Single(), Does.Contain("браузер недоступен"));
    }
}
