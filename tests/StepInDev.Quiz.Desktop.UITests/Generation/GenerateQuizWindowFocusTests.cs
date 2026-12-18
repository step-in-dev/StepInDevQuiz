using Avalonia.Controls;
using Avalonia.Headless;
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

    [AvaloniaTest]
    public void TypingIntoPromptBox_UpdatesViewModelPromptAndEnablesGenerate()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);

        window.KeyTextInput("Дроби, 7 класс");
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.Prompt, Is.EqualTo("Дроби, 7 класс"));
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.True);
    }
}
