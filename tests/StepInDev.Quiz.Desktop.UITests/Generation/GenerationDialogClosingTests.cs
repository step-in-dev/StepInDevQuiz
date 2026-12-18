using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class GenerationDialogClosingTests
{
    [AvaloniaTest]
    public void GenerateQuiz_TitleBarClose_WhenIdle_ClosesWithoutNestedClose()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        AssertIdleChromeClose(
            window,
            close => viewModel.CloseRequested = close,
            viewModel.ShouldCancelWindowClose,
            () => viewModel.AllowClose);
    }

    [AvaloniaTest]
    public void GenerateCrossword_TitleBarClose_WhenIdle_ClosesWithoutNestedClose()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateCrosswordViewModel(host.Shell, CrosswordGenerationMode.WordsAndClues);
        var window = new GenerateCrosswordWindow
        {
            Width = 640,
            Height = 560,
            DataContext = viewModel
        };
        AssertIdleChromeClose(
            window,
            close => viewModel.CloseRequested = close,
            viewModel.ShouldCancelWindowClose,
            () => viewModel.AllowClose);
    }

    [AvaloniaTest]
    public void CreateVariant_TitleBarClose_WhenIdle_ClosesWithoutNestedClose()
    {
        using var host = new EditorTestHost();
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, host.Seed.Title);
        var window = new CreateVariantWindow
        {
            Width = 640,
            DataContext = viewModel
        };
        AssertIdleChromeClose(
            window,
            close => viewModel.CloseRequested = close,
            viewModel.ShouldCancelWindowClose,
            () => viewModel.AllowClose);
    }

    private static void AssertIdleChromeClose(
        Window window,
        Action<Action> bindCloseRequested,
        Func<bool> shouldCancelWindowClose,
        Func<bool> allowClose)
    {
        var nestedClose = 0;
        bindCloseRequested(() => nestedClose++);
        GenerationDialogClosing.Bind(window, shouldCancelWindowClose);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        window.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.That(allowClose(), Is.True);
        Assert.That(nestedClose, Is.EqualTo(0));
        Assert.That(window.IsVisible, Is.False);
    }
}
