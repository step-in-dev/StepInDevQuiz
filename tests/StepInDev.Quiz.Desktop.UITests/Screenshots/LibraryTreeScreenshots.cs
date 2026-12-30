using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual evidence for the library tree: variant pills, practice icon, search and sort.
/// </summary>
[TestFixture]
[SetCulture("ru-RU")]
public sealed class LibraryTreeScreenshots
{
    private static readonly Guid GeometryId = Guid.Parse("6f1c2b4e-1d7a-4c55-9a51-2d7f0c1e9b31");
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(3));

    [AvaloniaTest]
    public async Task QuizLibrary_VariantsAndModes()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        var window = ShowQuizWorkspace(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-variants-modes"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_BelarusianVariants()
    {
        using var host = CreateBelarusianQuizHost();
        await host.Workspace.LoadAsync();
        var window = ShowQuizWorkspace(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-belarusian-variants"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_ActiveSearchAndSort()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        host.Workspace.SearchText = "урок 1";
        var window = ShowQuizWorkspace(host);

        Assert.That(host.Workspace.HasNoSearchResults, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-search-active"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_DateGroupedUpdatedNewest()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        var window = ShowQuizWorkspace(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-date-updated-newest"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_DateGroupedLastAttemptNewest()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        var window = ShowQuizWorkspace(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-date-last-attempt"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_MinimumPaneWidth()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Shell.TreePaneWidth = UiPreferences.MinTreePaneWidth;
        var window = ShowQuizWorkspace(host);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-min-width"));

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-min-width-date"));

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        host.Workspace.SearchText = "урок 1";
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-min-width-search"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_EmptySearchState()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        host.Workspace.SearchText = "биология";
        var window = ShowQuizWorkspace(host);

        Assert.That(host.Workspace.HasNoSearchResults, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-search-empty"));
    }

    [AvaloniaTest]
    public async Task CrosswordLibrary_DatesAndSearchBar()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый тест"));
        host.CrosswordService.Seed(Crossword("Животные", "ANML42", Now.AddDays(-3)));
        host.CrosswordService.Seed(Crossword("Растения", "PLNT77", Now.AddDays(-40)));
        host.CrosswordService.Seed(Crossword("Столицы Европы", "CPTL55", Now.AddDays(-400)));
        await host.Shell.CrosswordWorkspace.LoadAsync();
        var window = new Window
        {
            Width = 960,
            Height = 560,
            Content = new CrosswordWorkspaceView { DataContext = host.Shell.CrosswordWorkspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-crosswords"));

        host.Shell.CrosswordWorkspace.NowProvider = () => Now;
        host.Shell.CrosswordWorkspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-crosswords-date-grouped"));
    }

    private static EditorTestHost CreateBelarusianQuizHost()
    {
        const string folderName = "StepInDev. Python з чарапашкай";
        const string baseTitle = "1. Першыя крокі і рэдагаванне кода";
        var folderId = Guid.Parse("a3c8e1d0-4b27-4f91-9c6a-7e2d5b8f0a14");
        var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Черновик") with { UpdatedAt = Now.AddDays(-1) });
        host.Folders.Seed(new QuizFolderSummary(folderId, folderName, Now));
        Seed(host, baseTitle, Now, folderId);
        Seed(host, baseTitle + " — варыянт 2", Now.AddMinutes(-1), folderId);
        Seed(host, "8. Цыкл for", Now.AddMinutes(-2), folderId);
        Seed(host, "8. Цыкл for — варыянт 2", Now.AddMinutes(-3), folderId);
        return host;
    }

    private static EditorTestHost CreateQuizHost()
    {
        var opened = QuizContentFixtures.TwoQuestionsQuiz("Урок 1. Дроби — вариант 2") with { UpdatedAt = Now.AddDays(-19) };
        var host = new EditorTestHost(opened);
        host.Folders.Seed(new QuizFolderSummary(GeometryId, "Геометрия", Now));
        var lesson1 = Seed(host, "Урок 1. Дроби", Now.AddDays(-20));
        Seed(host, "Урок 1. Дроби — вариант 3", Now.AddDays(-19));
        var lesson10 = Seed(host, "Урок 10. Проценты", Now.AddDays(-2));
        Seed(host, "Урок 2. Повторение перед контрольной работой", Now.AddDays(-400), mode: QuizMode.Practice);
        Seed(host, "Треугольники", Now, GeometryId);
        Seed(host, "Окружности", Now.AddDays(-1), GeometryId, QuizMode.Practice);
        Seed(host, "Квадраты", Now.AddDays(-5), GeometryId);
        Seed(host, "Многоугольники", Now.AddDays(-19), GeometryId);
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Черновик") with { UpdatedAt = Now.AddDays(-3) }, null);
        host.QuizService.SeedLastAttemptAt(lesson1, Now.AddDays(-1));
        host.QuizService.SeedLastAttemptAt(lesson10, Now.AddDays(-2));
        return host;
    }

    private static Guid Seed(
        EditorTestHost host,
        string title,
        DateTimeOffset updatedAt,
        Guid? folderId = null,
        QuizMode mode = QuizMode.Control)
    {
        var content = QuizContentFixtures.TwoQuestionsQuiz(title) with { UpdatedAt = updatedAt, Mode = mode };
        host.QuizService.Seed(content, folderId);
        return content.Id;
    }

    private static Window ShowQuizWorkspace(EditorTestHost host)
    {
        var window = new Window
        {
            Width = 960,
            Height = 560,
            Content = new QuizWorkspaceView { DataContext = host.Workspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static CrosswordDetails Crossword(string title, string code, DateTimeOffset updatedAt)
    {
        var layout = CrosswordLayout.FromPlacements(
            1,
            3,
            [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное")]);
        return new CrosswordDetails(Guid.NewGuid(), title, code, null, layout, updatedAt, updatedAt);
    }
}
