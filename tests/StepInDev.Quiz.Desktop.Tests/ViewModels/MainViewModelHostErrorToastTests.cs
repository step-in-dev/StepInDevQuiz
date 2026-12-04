using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class MainViewModelHostErrorToastTests
{
    [Test]
    public async Task OpenUrl_WhenUriInvalid_ToastsError()
    {
        var notifier = new RecordingUserNotifier();
        var shell = new MainViewModel
        {
            Notifier = notifier,
            IsServerRunning = true,
            SelectedUrl = "not a uri"
        };

        await shell.OpenUrlCommand.ExecuteAsync(null);

        Assert.That(notifier.Errors.ToList(), Is.EqualTo(["Некорректный адрес."]));
    }
}
