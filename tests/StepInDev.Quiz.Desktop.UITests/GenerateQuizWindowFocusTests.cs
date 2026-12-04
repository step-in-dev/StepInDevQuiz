using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class GenerateQuizWindowFocusTests
{
    [AvaloniaTest]
    public void Opens_FocusesPromptBox()
    {
        using var host = new EditorTestHost();
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = new GenerateQuizViewModel(host.Shell)
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var focused = window.FocusManager?.GetFocusedElement();
        Assert.That(focused, Is.SameAs(window.PromptBox));
    }
}
