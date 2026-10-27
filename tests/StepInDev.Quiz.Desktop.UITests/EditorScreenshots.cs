using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

/// <summary>
/// Visual evidence for desktop UI changes. Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs;
/// add or adjust a scenario for the screen you changed.
/// </summary>
[TestFixture]
public sealed class EditorScreenshots
{
    [AvaloniaTest]
    public void Editor_ReadySingleChoiceQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Готовый тест", prompt: "Выберите «правильный» ответ — один"));
        var window = ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-single-choice"));
    }

    [AvaloniaTest]
    public void Editor_QuestionWithReadinessIssues()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Черновик", prompt: string.Empty, markCorrect: false));
        var window = ShowEditor(host);

        Assert.That(host.Editor.Questions[0].HasReadinessIssues, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-readiness-issues"));
    }

    private static Window ShowEditor(EditorTestHost host)
    {
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = new QuizEditorView { DataContext = host.Editor },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
}
