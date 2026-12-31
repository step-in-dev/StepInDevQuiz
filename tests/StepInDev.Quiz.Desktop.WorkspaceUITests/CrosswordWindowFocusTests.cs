using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class CrosswordWindowFocusTests
{
    [AvaloniaTest]
    public void Opens_FocusesTitleBox()
    {
        using var host = new EditorTestHost();
        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var focused = window.FocusManager?.GetFocusedElement();
        Assert.That(focused, Is.SameAs(window.TitleBox));
    }

    [AvaloniaTest]
    public void GenerateButtons_ShowToolTipWhenDisabled()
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

        Assert.That(viewModel.GenerateCluesCommand.CanExecute(null), Is.False);
        Assert.That(ToolTip.GetShowOnDisabled(window.GenerateCluesButton), Is.True);
        Assert.That(ToolTip.GetShowOnDisabled(window.GenerateWordsAndCluesButton), Is.True);
        Assert.That(
            ToolTip.GetTip(window.GenerateCluesButton),
            Is.EqualTo("Сгенерировать описания для слов"));
    }
}
