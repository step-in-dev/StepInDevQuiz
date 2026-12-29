using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual evidence for desktop UI changes. Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs;
/// add or adjust a scenario for the screen you changed.
/// </summary>
[TestFixture]
public sealed class CrosswordScreenshots
{
    [AvaloniaTest]
    public void CrosswordDialog_SharedPrefixWords()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(1))
        {
            Title = "Кроссворд",
            InputText = string.Join(
                Environment.NewLine,
                "fff - dddd",
                "fff1 - dddd",
                "fff2 - dddd",
                "fff3 - dddd",
                "fff4 - dddd",
                "fff5 - dddd",
                "fff6 - dddd")
        };
        viewModel.GenerateCommand.Execute(null);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.IsStatusError, Is.False, () => viewModel.Status);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-shared-prefix"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_DigitsAndHyphen()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(4))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                "WIFI-6 - стандарт беспроводной связи",
                "I-9 - процессор Intel")
        };
        viewModel.GenerateCommand.Execute(null);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.Status, Does.Contain("Размещено"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-digits-hyphen"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_LongStatusIsCapped()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                Enumerable.Range(1, 20).Select(i => $"строка{i}"))
        };
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.IsStatusError, Is.True);
        var statusScroll = window.FindControl<ScrollViewer>("StatusScroll");
        Assert.That(statusScroll, Is.Not.Null);
        Assert.That(statusScroll!.Bounds.Height, Is.LessThanOrEqualTo(180));
        Assert.That(statusScroll.Bounds.Height, Is.GreaterThan(40));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-long-status"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_PlaceholderUsesHyphen()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42));

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(window.TitleBox));
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-placeholder"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_EmptyStatusFillsWords()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                "ПРОЦЕССОР — главная микросхема компьютера",
                "ПАМЯТЬ — устройство хранения данных",
                "ПРОГРАММА — набор инструкций",
                "МОНИТОР — устройство вывода изображения")
        };

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.HasStatus, Is.False);
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-empty-status"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_Generated()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                "ПРОЦЕССОР — главная микросхема компьютера",
                "ПАМЯТЬ — устройство хранения данных",
                "ПРОГРАММА — набор инструкций",
                "МОНИТОР — устройство вывода изображения",
                "МЫШЬ — устройство ввода",
                "КЛАВИАТУРА — устройство ввода текста",
                "ФАЙЛ — именованная область данных",
                "СЕТЬ — связь между компьютерами",
                "БАЙТ — единица информации",
                "ЖЖЖ — слово без общих букв")
        };
        viewModel.GenerateCommand.Execute(null);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.Status, Does.Contain("Размещено"));
        Assert.That(viewModel.Status, Does.Contain("Не удалось разместить: ЖЖЖ"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-generated"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_SaveUnplacedConfirm()
    {
        var window = new ConfirmWindow
        {
            Title = CrosswordViewModel.UnplacedSaveConfirmTitle,
            Message = CrosswordViewModel.FormatUnplacedSaveConfirm(["ЖЖЖ"])
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.Title, Is.EqualTo("Сохранить"));
        Assert.That(window.Message, Does.Contain("ЖЖЖ"));
        Assert.That(window.Message, Does.Contain("не будут сохранены"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-save-unplaced-confirm"));
    }

    [AvaloniaTest]
    public void Shell_CrosswordSectionTabs()
    {
        using var host = new EditorTestHost();
        host.Shell.SelectedSection = WorkspaceSection.Crosswords;
        host.Shell.CurrentPage = host.Shell.CrosswordWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(host.Shell.IsCrosswordsSection, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-crossword-section-tabs"));
    }

    [AvaloniaTest]
    public void CrosswordWorkspace_TreeLongNamesEllipsis()
    {
        using var host = new EditorTestHost();
        CrosswordTreeTrimmedToolTipTests.SeedTree(host.Shell.CrosswordWorkspace);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new CrosswordWorkspaceView { DataContext = host.Shell.CrosswordWorkspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-tree-long-names-ellipsis"));
    }

    [AvaloniaTest]
    public void CrosswordDetails_PreviewWithLetters()
    {
        using var host = new EditorTestHost();
        var generated = CrosswordGenerator.Generate(
            [
                new CrosswordEntry("КОТ", "животное"),
                new CrosswordEntry("ТОК", "электричество")
            ],
            new Random(1));
        var now = DateTimeOffset.UtcNow;
        var details = new CrosswordDetailsViewModel(
            host.Shell,
            host.Shell.CrosswordWorkspace,
            new CrosswordDetails(
                Guid.NewGuid(),
                "Информатика",
                JoinCode.Generate(),
                FolderId: null,
                generated.Layout,
                now,
                now));

        var window = new Window
        {
            Width = 640,
            Height = 480,
            Content = new CrosswordDetailsView { DataContext = details }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(details.Preview.HasLayout, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-details-preview"));
    }

    [AvaloniaTest]
    public async Task CrosswordWorkspace_EmptyState()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        var window = new Window
        {
            Width = 1100,
            Height = 720,
            Content = new CrosswordWorkspaceView { DataContext = workspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.ShowCustomEmptyState, Is.True);
        var emptyState = window.GetVisualDescendants().OfType<LibraryEmptyStateView>().Single();
        Assert.That(emptyState.IsVisible, Is.True);
        Assert.That(emptyState.Title, Is.EqualTo("Пока нет кроссвордов"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-workspace-empty"));
    }

    [AvaloniaTest]
    public async Task QuizWorkspace_EmptyState()
    {
        using var host = new EditorTestHost();
        await host.QuizService.Delete(host.Seed.Id);
        var workspace = host.Shell.QuizWorkspace;
        await workspace.LoadAsync();

        var window = new Window
        {
            Width = 1100,
            Height = 720,
            Content = new QuizWorkspaceView { DataContext = workspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.ShowCustomEmptyState, Is.True);
        var emptyState = window.GetVisualDescendants().OfType<LibraryEmptyStateView>().Single();
        Assert.That(emptyState.IsVisible, Is.True);
        Assert.That(emptyState.Title, Is.EqualTo("Пока нет тестов"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "quiz-workspace-empty"));
    }
}
