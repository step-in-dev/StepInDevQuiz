using Avalonia.Controls.Notifications;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class CrosswordDetailsViewModelTests
{
    [Test]
    public async Task CopyCodeCommand_CopiesCodeAndNotifies()
    {
        using var host = new EditorTestHost();
        var details = CrosswordFixtures.Details("Кот");
        string? copied = null;
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details)
        {
            CopyTextAsync = text =>
            {
                copied = text;
                return Task.FromResult(true);
            }
        };

        await viewModel.CopyCodeCommand.ExecuteAsync(null);

        Assert.That(copied, Is.EqualTo(details.Code));
        Assert.That(host.Notifier.Successes, Does.Contain("Код скопирован"));
    }

    [Test]
    public async Task CopyCodeCommand_WhenCopyFails_DoesNotNotify()
    {
        using var host = new EditorTestHost();
        var details = CrosswordFixtures.Details("Кот");
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details)
        {
            CopyTextAsync = _ => Task.FromResult(false)
        };

        await viewModel.CopyCodeCommand.ExecuteAsync(null);

        Assert.That(host.Notifier.Successes, Is.Empty);
    }

    [Test]
    public async Task CopyCrosswordUrlCommand_CopiesTakeUrl()
    {
        using var host = new EditorTestHost();
        host.Shell.SelectedUrl = "http://127.0.0.1:5055";
        var details = CrosswordFixtures.Details("Кот");
        string? copied = null;
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details)
        {
            CopyTextAsync = text =>
            {
                copied = text;
                return Task.FromResult(true);
            }
        };

        await viewModel.CopyCrosswordUrlCommand.ExecuteAsync(null);

        Assert.That(copied, Is.EqualTo($"http://127.0.0.1:5055/take/{details.Code}"));
        Assert.That(host.Notifier.Successes, Does.Contain("Адрес скопирован"));
    }

    [Test]
    public async Task TakeInBrowserCommand_OpensTakeUrl()
    {
        using var host = new EditorTestHost();
        host.Shell.SelectedUrl = "http://127.0.0.1:5055/";
        var details = CrosswordFixtures.Details("Кот");
        string? opened = null;
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details)
        {
            OpenUriAsync = url =>
            {
                opened = url;
                return Task.CompletedTask;
            }
        };

        await viewModel.TakeInBrowserCommand.ExecuteAsync(null);

        Assert.That(opened, Is.EqualTo($"http://127.0.0.1:5055/take/{details.Code}"));
    }

    [Test]
    public async Task TakeInBrowserCommand_WithoutUrl_Warns()
    {
        using var host = new EditorTestHost();
        host.Shell.SelectedUrl = null;
        var details = CrosswordFixtures.Details("Кот");
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details);

        await viewModel.TakeInBrowserCommand.ExecuteAsync(null);

        Assert.That(
            host.Notifier.Notifications.Any(item =>
                item.Type == NotificationType.Warning && item.Message == "Нет адреса для кроссворда"),
            Is.True);
    }

    [Test]
    public async Task RegenerateCodeCommand_UpdatesCodeAfterConfirm()
    {
        using var host = new EditorTestHost();
        var details = CrosswordFixtures.Details("Кот");
        host.CrosswordService.Seed(details);
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details)
        {
            ConfirmAsync = (_, _) => Task.FromResult(true)
        };

        await viewModel.RegenerateCodeCommand.ExecuteAsync(null);

        Assert.That(viewModel.Code, Is.Not.EqualTo(details.Code));
        Assert.That(host.Notifier.Successes, Does.Contain("Код обновлён"));
        Assert.That(host.CrosswordService.Items[details.Id].Code, Is.EqualTo(viewModel.Code));
    }

    [Test]
    public async Task RegenerateCodeCommand_Cancelled_KeepsCode()
    {
        using var host = new EditorTestHost();
        var details = CrosswordFixtures.Details("Кот");
        host.CrosswordService.Seed(details);
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details)
        {
            ConfirmAsync = (_, _) => Task.FromResult(false)
        };

        await viewModel.RegenerateCodeCommand.ExecuteAsync(null);

        Assert.That(viewModel.Code, Is.EqualTo(details.Code));
        Assert.That(host.Notifier.Successes, Is.Empty);
    }

    [Test]
    public async Task FailedRename_ToastsOncePerFailureStreak()
    {
        using var host = new EditorTestHost();
        var details = CrosswordFixtures.Details("Кот");
        host.CrosswordService.Seed(details);
        host.CrosswordService.FailNextRenameCount = 2;
        host.CrosswordService.RenameFailureMessage = "Диск недоступен";
        var viewModel = new CrosswordDetailsViewModel(host.Shell, host.Shell.CrosswordWorkspace, details);

        viewModel.Title = "Пёс";
        await Assert.ThatAsync(
            async () => await viewModel.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        viewModel.Title = "Ёж";
        await Assert.ThatAsync(
            async () => await viewModel.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        viewModel.Title = "Кот";
        await viewModel.SaveQuietAsync();
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));

        host.CrosswordService.FailNextRenameCount = 1;
        viewModel.Title = "Лиса";
        await Assert.ThatAsync(
            async () => await viewModel.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен", "Диск недоступен"]));
    }
}
