using Avalonia.Headless;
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

    [AvaloniaTest]
    public void TypingIntoPromptBox_UpdatesViewModelPromptAndEnablesGenerate()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateCrosswordViewModel(host.Shell, CrosswordGenerationMode.WordsAndClues);
        var window = new GenerateCrosswordWindow
        {
            Width = 640,
            Height = 560,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);

        window.KeyTextInput("Информатика, 5 класс");
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.Prompt, Is.EqualTo("Информатика, 5 класс"));
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.True);
    }
}
