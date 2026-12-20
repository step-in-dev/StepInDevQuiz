using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingWorkspaceViewModelTests
{
    [Test]
    public async Task Load_ShowsCustomAndBuiltInTexts()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;

        await workspace.LoadAsync();

        Assert.That(workspace.CatalogCode, Is.EqualTo(host.TypingCatalog.Settings.Code));
        Assert.That(workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Any(node => node.Id == id), Is.True);
        Assert.That(workspace.BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>().Count(), Is.EqualTo(60));
    }

    [Test]
    public async Task LanguageFilter_HidesOtherLanguages()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", TypingLanguage.Ru));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Cat", "The cat sits here.", TypingLanguage.En));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.FilterBeCommand.Execute(null);

        Assert.That(workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>(), Is.Empty);
        Assert.That(
            workspace.BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>().All(node => node.Language == TypingLanguage.Be),
            Is.True);
    }

    [Test]
    public async Task SelectCatalog_OpensSettingsPane()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        await workspace.SelectCatalogCommand.ExecuteAsync(null);

        Assert.That(workspace.IsCatalogSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingCatalogSettingsViewModel>());
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        catalog.EnableEn = false;
        await catalog.SaveQuietAsync();
        Assert.That(host.TypingCatalog.UpdateCallCount, Is.GreaterThan(0));
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.False);
    }

    private static TypingTextDetails Details(
        Guid id,
        string title,
        string body,
        TypingLanguage language = TypingLanguage.Ru) =>
        new(id, title, language, body, "AAAAAA", null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
}
