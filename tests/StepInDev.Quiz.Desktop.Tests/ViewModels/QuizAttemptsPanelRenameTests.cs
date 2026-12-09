using Avalonia.Controls.Notifications;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptsPanelRenameTests
{
    [Test]
    public async Task RenameAttemptCommand_WhenConfirmed_RenamesAndRefreshesRow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz();
        await using var host = new AttemptsPanelTestHost();
        var summary = FakeQuizAttemptService.Summary("Иванов");
        host.Attempts.Seed(quiz.Id, summary);
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 1);

        string? capturedTitle = null;
        string? capturedInitial = null;
        int capturedMaxLength = 0;
        host.Panel.PromptTextAsync = (title, _, initial, _, maxLength) =>
        {
            capturedTitle = title;
            capturedInitial = initial;
            capturedMaxLength = maxLength;
            return Task.FromResult<string?>("  Иванов Иван  ");
        };

        await host.Panel.RenameAttemptCommand.ExecuteAsync(host.Panel.Attempts[0]);

        Assert.That(capturedTitle, Is.EqualTo("Переименовать ученика"));
        Assert.That(capturedInitial, Is.EqualTo("Иванов"));
        Assert.That(capturedMaxLength, Is.EqualTo(QuizAttemptLimits.FullNameMaxLength));
        Assert.That(host.Attempts.RenameCalls, Has.Count.EqualTo(1));
        Assert.That(host.Attempts.RenameCalls[0], Is.EqualTo((summary.Id, "Иванов Иван")));
        Assert.That(host.Panel.Attempts[0].FullName, Is.EqualTo("Иванов Иван"));
    }

    [Test]
    public async Task RenameAttemptCommand_WhenCancelled_DoesNotCallService()
    {
        var quiz = QuizContentFixtures.EmptyQuiz();
        await using var host = new AttemptsPanelTestHost();
        host.Attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Иванов"));
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 1);

        host.Panel.PromptTextAsync = (_, _, _, _, _) => Task.FromResult<string?>(null);

        await host.Panel.RenameAttemptCommand.ExecuteAsync(host.Panel.Attempts[0]);

        Assert.That(host.Attempts.RenameCalls, Is.Empty);
        Assert.That(host.Panel.Attempts[0].FullName, Is.EqualTo("Иванов"));
    }

    [Test]
    public async Task RenameAttemptCommand_WhenUnchangedAfterTrim_DoesNotCallService()
    {
        var quiz = QuizContentFixtures.EmptyQuiz();
        await using var host = new AttemptsPanelTestHost();
        host.Attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Иванов"));
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 1);

        host.Panel.PromptTextAsync = (_, _, _, _, _) => Task.FromResult<string?>("  Иванов  ");

        await host.Panel.RenameAttemptCommand.ExecuteAsync(host.Panel.Attempts[0]);

        Assert.That(host.Attempts.RenameCalls, Is.Empty);
    }

    [Test]
    public async Task RenameAttemptCommand_WhenBlankAfterTrim_DoesNotCallService()
    {
        var quiz = QuizContentFixtures.EmptyQuiz();
        await using var host = new AttemptsPanelTestHost();
        host.Attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Иванов"));
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 1);

        host.Panel.PromptTextAsync = (_, _, _, _, _) => Task.FromResult<string?>("   ");

        await host.Panel.RenameAttemptCommand.ExecuteAsync(host.Panel.Attempts[0]);

        Assert.That(host.Attempts.RenameCalls, Is.Empty);
        Assert.That(host.Panel.Attempts[0].FullName, Is.EqualTo("Иванов"));
    }

    [Test]
    public async Task RenameAttemptCommand_WhenServiceThrows_ShowsErrorNotification()
    {
        var quiz = QuizContentFixtures.EmptyQuiz();
        await using var host = new AttemptsPanelTestHost();
        host.Attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Иванов"));
        host.Attempts.RenameException = new QuizAttemptInvalidException("Попытка не найдена.");
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 1);

        host.Panel.PromptTextAsync = (_, _, _, _, _) => Task.FromResult<string?>("Петров Пётр");

        await host.Panel.RenameAttemptCommand.ExecuteAsync(host.Panel.Attempts[0]);

        Assert.That(host.Notifier.Notifications, Has.Count.EqualTo(1));
        Assert.That(host.Notifier.Notifications[0].Type, Is.EqualTo(NotificationType.Error));
        Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("Не удалось переименовать"));
        Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("Попытка не найдена."));
    }

    [Test]
    [TestCase(QuizAttemptStatus.Opened)]
    [TestCase(QuizAttemptStatus.Submitted)]
    public async Task RenameAttemptCommand_UpdatesOpenAnswersWindowTitle_WithoutMarkingStale(
        QuizAttemptStatus status)
    {
        var quiz = QuizContentFixtures.EmptyQuiz();
        await using var host = new AttemptsPanelTestHost();
        var stamp = QuizContentFixtures.CreatedAt.AddMinutes(2);
        var summary = new QuizAttemptSummary(
            Guid.NewGuid(),
            "Иванов",
            status,
            QuizContentFixtures.CreatedAt,
            status == QuizAttemptStatus.Submitted ? stamp : null,
            Correct: 1,
            Total: 1,
            ProgressUpdatedAt: stamp);
        host.Attempts.Seed(quiz.Id, summary);
        host.Attempts.SeedDetail(
            summary.Id,
            new QuizAttemptDetail(
                summary.Id,
                """{"answers":[]}""",
                """{"correct":1,"total":1,"questions":[]}""",
                """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}"""));
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 1);

        QuizAttemptAnswersViewModel? openedWindowVm = null;
        host.Panel.ShowAnswers = vm => openedWindowVm = vm;
        await host.Panel.OpenAnswersCommand.ExecuteAsync(host.Panel.Attempts[0]);
        Assert.That(openedWindowVm, Is.Not.Null);
        await openedWindowVm!.LoadSnapshotAsync();
        Assert.That(openedWindowVm.FullName, Is.EqualTo("Иванов"));
        Assert.That(openedWindowVm.IsStale, Is.False);

        host.Panel.PromptTextAsync = (_, _, _, _, _) => Task.FromResult<string?>("Иванов Иван");
        await host.Panel.RenameAttemptCommand.ExecuteAsync(host.Panel.Attempts[0]);

        Assert.That(openedWindowVm.FullName, Is.EqualTo("Иванов Иван"));
        Assert.That(openedWindowVm.IsStale, Is.False);
    }
}
