using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptsPanelViewModelTests
{
    [Test]
    public void TabHeader_ReflectsAttemptCount()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var panel = host.Workspace.AttemptsPanel;

        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));

        panel.Attempts.Add(CreateRow("Alice"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));

        panel.Attempts.Add(CreateRow("Bob"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (2)"));

        panel.Attempts.Clear();
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));
    }

    [Test]
    public void SwitchingEditor_ClearsStaleAttemptsImmediately()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz("A"));
        var panel = host.Workspace.AttemptsPanel;
        panel.Attempts.Add(CreateRow("Alice"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));

        var second = new QuizEditorViewModel(
            host.Shell,
            host.Workspace,
            QuizDraftFixtures.EmptyQuiz("B"));
        host.Workspace.AttachEditorForTests(second);

        Assert.That(panel.Attempts, Is.Empty);
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));
    }

    [Test]
    public async Task SwitchingEditor_LoadsNewQuizAttemptsWithoutWaitingForPoll()
    {
        var quizA = QuizDraftFixtures.EmptyQuiz("A");
        var quizB = QuizDraftFixtures.EmptyQuiz("B");
        var attempts = new FakeQuizAttemptService();
        attempts.SetCollectStudentInfo(quizA.Code, true);
        attempts.SetCollectStudentInfo(quizB.Code, true);
        attempts.Seed(quizA.Id, FakeQuizAttemptService.Summary("Alice"));
        attempts.Seed(quizB.Id, FakeQuizAttemptService.Summary("Bob"));

        var drafts = new FakeQuizDraftService();
        drafts.Seed(quizA);
        drafts.Seed(quizB);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizDraftService>(_ => drafts)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        var editorA = new QuizEditorViewModel(shell, workspace, quizA);
        workspace.AttachEditorForTests(editorA);

        var panel = workspace.AttemptsPanel;
        await WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Alice");

        var editorB = new QuizEditorViewModel(shell, workspace, quizB);
        workspace.AttachEditorForTests(editorB);

        // Fake attempt I/O completes synchronously, so the new quiz can already be loaded
        // before the next await — the important part is we do not wait for the 2s poll.
        await WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Bob");
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));
    }

    private static QuizAttemptRowViewModel CreateRow(string fullName) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            fullName,
            QuizAttemptStatus.Opened,
            QuizDraftFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null,
            AnswersJson: null,
            GradeJson: null,
            QuizSnapshotJson: null));

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Timed out waiting for attempts panel to update.");
    }
}
