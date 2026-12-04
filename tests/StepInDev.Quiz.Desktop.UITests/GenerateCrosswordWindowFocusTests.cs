using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class GenerateCrosswordWindowFocusTests
{
    [AvaloniaTest]
    public void WordsAndClues_Opens_FocusesPromptBox()
    {
        using var host = new EditorTestHost();
        var window = new GenerateCrosswordWindow
        {
            Width = 640,
            Height = 560,
            DataContext = new GenerateCrosswordViewModel(host.Shell, CrosswordGenerationMode.WordsAndClues)
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var focused = window.FocusManager?.GetFocusedElement();
        Assert.That(focused, Is.SameAs(window.PromptBox));
    }

    [AvaloniaTest]
    public void CluesOnly_Opens_FocusesPromptBox()
    {
        using var host = new EditorTestHost();
        var window = new GenerateCrosswordWindow
        {
            Width = 640,
            Height = 560,
            DataContext = new GenerateCrosswordViewModel(
                host.Shell,
                CrosswordGenerationMode.CluesOnly,
                wordsNeedingClue: ["ПРОЦЕССОР"])
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var focused = window.FocusManager?.GetFocusedElement();
        Assert.That(focused, Is.SameAs(window.PromptBox));
    }
}
