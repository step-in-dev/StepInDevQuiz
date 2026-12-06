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
/// Visual evidence for the library tree: variant pills, two-line rows, search and sort.
/// </summary>
[TestFixture]
[SetCulture("ru-RU")]
public sealed class LibraryTreeScreenshots
{
    private static readonly Guid GeometryId = Guid.Parse("6f1c2b4e-1d7a-4c55-9a51-2d7f0c1e9b31");

    [AvaloniaTest]
    public async Task QuizLibrary_VariantsModesAndSubtitles()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        var window = ShowQuizWorkspace(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-variants-modes"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_ActiveSearchAndSort()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        host.Workspace.SearchText = "урок 1";
        var window = ShowQuizWorkspace(host);

        Assert.That(host.Workspace.HasNoSearchResults, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-search-active"));
    }

    [AvaloniaTest]
    public async Task QuizLibrary_MinimumPaneWidth()
    {
        using var host = CreateQuizHost();
        await host.Workspace.LoadAsync();
        host.Workspace.TreePaneWidth = UiPreferences.MinTreePaneWidth;
        var window = ShowQuizWorkspace(host);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "library-tree-min-width"));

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
        var now = DateTimeOffset.Now;
        host.CrosswordService.Seed(Crossword("Животные", "ANML42", now.AddDays(-3)));
        host.CrosswordService.Seed(Crossword("Растения", "PLNT77", now.AddDays(-40)));
        host.CrosswordService.Seed(Crossword("Столицы Европы", "CPTL55", now.AddDays(-400)));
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
    }

    private static EditorTestHost CreateQuizHost()
    {
        var now = DateTimeOffset.Now;
        var opened = QuizContentFixtures.TwoQuestionsQuiz("Урок 1. Дроби — вариант 2") with { UpdatedAt = now.AddDays(-19) };
        var host = new EditorTestHost(opened);
        host.Folders.Seed(new QuizFolderSummary(GeometryId, "Геометрия", now));
        var lesson1 = Seed(host, "Урок 1. Дроби", now.AddDays(-20));
        Seed(host, "Урок 1. Дроби — вариант 3", now.AddDays(-19));
        var lesson10 = Seed(host, "Урок 10. Проценты", now.AddDays(-2));
        Seed(host, "Урок 2. Повторение перед контрольной работой", now.AddDays(-400), mode: QuizMode.Practice);
        Seed(host, "Треугольники", now.AddDays(-5), GeometryId);
        Seed(host, "Окружности", now.AddDays(-7), GeometryId, QuizMode.Practice);
        host.QuizService.SeedAttemptStats(lesson1, 28, now.AddDays(-1));
        host.QuizService.SeedAttemptStats(lesson10, 3, now.AddDays(-2));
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
