using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class DebouncedSaveControllerTests
{
    [Test]
    public async Task SaveDebouncedAsync_Failure_ToastsOncePerStreakAndRecovers()
    {
        using var host = new EditorTestHost();
        var controller = new DebouncedSaveController(
            host.Shell,
            host.Shell.TypingWorkspace.NotifyError,
            TimeSpan.FromMilliseconds(20));
        var failures = new FailureCounter { Remaining = 2 };

        await controller.SaveDebouncedAsync(_ => failures.FailOrSucceed());
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Shell.SaveError, Is.EqualTo("Диск недоступен"));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        await controller.SaveDebouncedAsync(_ => failures.FailOrSucceed());
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        await controller.SaveDebouncedAsync(_ => failures.FailOrSucceed());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        failures.Remaining = 1;
        await controller.SaveDebouncedAsync(_ => failures.FailOrSucceed());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен", "Диск недоступен"]));
    }

    [Test]
    public async Task SaveNowAsync_Failure_WrapsQuizSaveExceptionAndToastsOncePerStreak()
    {
        using var host = new EditorTestHost();
        var controller = new DebouncedSaveController(
            host.Shell,
            host.Shell.TypingWorkspace.NotifyError,
            TimeSpan.FromMilliseconds(20));
        var failures = new FailureCounter { Remaining = 2 };

        await Assert.ThatAsync(
            async () => await controller.SaveNowAsync(_ => failures.FailOrSucceed()),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        await Assert.ThatAsync(
            async () => await controller.SaveNowAsync(_ => failures.FailOrSucceed()),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        await controller.SaveNowAsync(_ => failures.FailOrSucceed());

        failures.Remaining = 1;
        await Assert.ThatAsync(
            async () => await controller.SaveNowAsync(_ => failures.FailOrSucceed()),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен", "Диск недоступен"]));
    }

    [Test]
    public async Task CancelPending_CancelsDebounceWithoutFailingOrToasting()
    {
        using var host = new EditorTestHost();
        var controller = new DebouncedSaveController(
            host.Shell,
            host.Shell.TypingWorkspace.NotifyError,
            TimeSpan.FromMilliseconds(200));
        var persisted = 0;

        var save = controller.SaveDebouncedAsync(_ =>
        {
            persisted++;
            return Task.CompletedTask;
        });
        controller.CancelPending();
        await save;

        Assert.That(persisted, Is.EqualTo(0));
        Assert.That(host.Shell.SaveState, Is.Not.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors, Is.Empty);
    }

    private sealed class FailureCounter
    {
        public int Remaining { get; set; }

        public Task FailOrSucceed()
        {
            if (Remaining > 0)
            {
                Remaining--;
                throw new IOException("Диск недоступен");
            }

            return Task.CompletedTask;
        }
    }
}
