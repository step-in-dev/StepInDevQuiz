using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

[TestFixture]
public sealed class TypingScreenshots
{
    [AvaloniaTest]
    public async Task TypingWorkspace_CustomEditorNormalizeBanner()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Черновик",
            TypingLanguage.Ru,
            "«Кот сидит на окне» — тире…",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.TypingWorkspace.SelectedNode = host.Shell.TypingWorkspace.CustomNodes
            .OfType<TypingCustomTextNodeViewModel>()
            .Single();
        await WaitForEditor(host);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(host.Shell.IsTypingSection, Is.True);
        Assert.That(host.Shell.TypingWorkspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.HasUnsupportedChars, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-normalize-banner"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_MixedDraftNormalizeBanner()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Смешанный",
            TypingLanguage.Ru,
            "Кот’ Hello!!!!",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.TypingWorkspace.SelectedNode = host.Shell.TypingWorkspace.CustomNodes
            .OfType<TypingCustomTextNodeViewModel>()
            .Single();
        await WaitForEditor(host);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.CanNormalizeForKeyboard, Is.True);
        Assert.That(
            editor.UnsupportedCharsSummary,
            Does.Contain("затем уберите оставшиеся символы или смените язык текста."));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-mixed-normalize-banner"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_BuiltInPreview()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.TypingWorkspace.SelectedNode = host.Shell.TypingWorkspace.BuiltInNodes
            .OfType<TypingBuiltInTextNodeViewModel>()
            .First(node => node.Id == "be-warmup-01");
        await WaitForEditor(host);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-built-in-preview"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_CatalogSettings()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectCatalogCommand.ExecuteAsync(null);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(
            host.Shell.TypingWorkspace.SelectedRightPane,
            Is.InstanceOf<TypingCatalogSettingsViewModel>());
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-catalog-settings"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_FilteredRuBuiltIn()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.TypingWorkspace.FilterRuCommand.Execute(null);
        host.Shell.TypingWorkspace.SelectedNode = host.Shell.TypingWorkspace.BuiltInNodes
            .OfType<TypingBuiltInTextNodeViewModel>()
            .First(node => node.Title == "Дом и двор");
        await WaitForEditor(host);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.That(editor.Title, Is.EqualTo("Дом и двор"));
        Assert.That(
            host.Shell.TypingWorkspace.BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>()
                .All(node => !node.ShowLanguageBadge),
            Is.True);
        Assert.That(
            host.Shell.TypingWorkspace.BuiltInNodes.OfType<TypingBuiltInGroupNodeViewModel>()
                .Any(node => node.Title == "RU"),
            Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-filtered-ru"));
    }

    private static async Task WaitForEditor(EditorTestHost host)
    {
        for (var i = 0; i < 20; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (host.Shell.TypingWorkspace.SelectedRightPane is TypingTextEditorViewModel)
            {
                return;
            }

            await Task.Delay(25);
        }
    }
}
