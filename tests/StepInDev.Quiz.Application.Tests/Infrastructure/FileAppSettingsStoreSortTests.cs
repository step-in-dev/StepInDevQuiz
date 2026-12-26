using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileAppSettingsStoreSortTests
{
    [Test]
    public async Task Update_RoundTripsLibrarySortOrdersAsEnumNames()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        var store = new FileAppSettingsStore(path);

        await store.Update((UiPreferences current) => current with
        {
            QuizSortOrder = LibrarySortOrder.LastAttemptNewest,
            CrosswordSortOrder = LibrarySortOrder.UpdatedNewest
        });
        var loaded = await LoadUi(path);

        Assert.That(loaded.QuizSortOrder, Is.EqualTo(LibrarySortOrder.LastAttemptNewest));
        Assert.That(loaded.CrosswordSortOrder, Is.EqualTo(LibrarySortOrder.UpdatedNewest));
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var ui = document.RootElement.GetProperty("ui");
        Assert.That(ui.GetProperty("quizSortOrder").GetString(), Is.EqualTo("LastAttemptNewest"));
        Assert.That(ui.GetProperty("crosswordSortOrder").GetString(), Is.EqualTo("UpdatedNewest"));
    }

    [Test]
    public async Task Load_MissingOrUnknownSortOrders_FallBackToTitle()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        await File.WriteAllTextAsync(path, """
            {
              "ui": {
                "treePaneWidth": 300,
                "quizSortOrder": "Popularity",
                "crosswordSortOrder": "lastattemptnewest"
              }
            }
            """);

        var loaded = await LoadUi(path);

        Assert.That(loaded.QuizSortOrder, Is.EqualTo(LibrarySortOrder.Title));
        Assert.That(loaded.CrosswordSortOrder, Is.EqualTo(LibrarySortOrder.Title), "Crosswords have no attempts to sort by.");
        Assert.That(loaded.TreePaneWidth, Is.EqualTo(300));
    }

    [Test]
    public async Task Load_SortOrderNamesAreCaseInsensitive()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        await File.WriteAllTextAsync(path, """{ "ui": { "quizSortOrder": "updatednewest" } }""");

        var loaded = await LoadUi(path);

        Assert.That(loaded.QuizSortOrder, Is.EqualTo(LibrarySortOrder.UpdatedNewest));
    }

    [Test]
    public async Task Update_RoundTripsTypingSortAndCollapsedFolders()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        var store = new FileAppSettingsStore(path);
        var folderId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        await store.Update((UiPreferences current) => current with
        {
            TypingSortOrder = LibrarySortOrder.UpdatedNewest,
            TypingCollapsedFolderIds = [folderId]
        });
        var loaded = await LoadUi(path);

        Assert.That(loaded.TypingSortOrder, Is.EqualTo(LibrarySortOrder.UpdatedNewest));
        Assert.That(loaded.TypingCollapsedFolderIds, Is.EqualTo(new[] { folderId }));
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var ui = document.RootElement.GetProperty("ui");
        Assert.That(ui.GetProperty("typingSortOrder").GetString(), Is.EqualTo("UpdatedNewest"));
    }

    [Test]
    public async Task Load_TypingLastAttemptSort_PreservesLastAttemptNewest()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        await File.WriteAllTextAsync(path, """{ "ui": { "typingSortOrder": "LastAttemptNewest" } }""");

        var loaded = await LoadUi(path);

        Assert.That(loaded.TypingSortOrder, Is.EqualTo(LibrarySortOrder.LastAttemptNewest));
    }

    private static Task<UiPreferences> LoadUi(string path) =>
        ((IUiPreferencesStore)new FileAppSettingsStore(path)).Load();
}
