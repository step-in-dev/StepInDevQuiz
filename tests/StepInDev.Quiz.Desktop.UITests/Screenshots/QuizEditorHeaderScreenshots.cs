using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual and click-path evidence for the quiz editor header add split-button.
/// Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs.
/// </summary>
[TestFixture]
public sealed class QuizEditorHeaderScreenshots
{
    [AvaloniaTest]
    public void Header_AddSplitButton_PrimaryClickAddsExactlyOneQuestion()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var window = ScreenshotHosts.ShowEditor(host);
        var split = AddSplit(window);
        var before = host.Editor.Questions.Count;

        Click(window, PrimaryButton(split));

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(before + 1));
    }

    [AvaloniaTest]
    public void Header_AddSplitButton_MenuOpen_PasteDisabled()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Добавление вопроса", prompt: "Pick one"));
        var window = ScreenshotHosts.ShowEditor(host);
        var header = Header(window);
        OpenAddMenu(window);

        Assert.That(MenuItem(header, "GenerateQuestionsMenuItem").IsEffectivelyEnabled, Is.True);
        Assert.That(MenuItem(header, "PasteQuestionMenuItem").IsEffectivelyEnabled, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-header-add-menu-paste-disabled"));
    }

    [AvaloniaTest]
    public void Header_AddSplitButton_MenuOpen_PasteEnabled()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Вставка вопроса", prompt: "Pick one"));
        var window = ScreenshotHosts.ShowEditor(host);
        var source = host.Editor.Questions[0];
        host.Editor.CopyQuestionCommand.Execute(source);
        Dispatcher.UIThread.RunJobs();

        var header = Header(window);
        OpenAddMenu(window);
        var pasteItem = MenuItem(header, "PasteQuestionMenuItem");
        Assert.That(pasteItem.IsEffectivelyEnabled, Is.True);
        Assert.That(ToolTip.GetTip(pasteItem)?.ToString(), Does.Contain(host.Editor.PasteTooltip));

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-header-add-menu-paste-enabled"));

        pasteItem.Command!.Execute(pasteItem.CommandParameter);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        Assert.That(host.Editor.Questions[1].Id, Is.Not.EqualTo(source.Id));
        Assert.That(host.Editor.Questions[1].Prompt, Is.EqualTo(source.Prompt));
    }

    [AvaloniaTest]
    public void Header_AddSplitButton_DisabledAtCapacity()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.ManyQuestionsQuiz(
                QuizLimits.MaxQuestionsPerQuiz,
                title: "Лимит вопросов"));
        var window = ScreenshotHosts.ShowEditor(host);
        var split = AddSplit(window);

        Assert.That(split.IsEffectivelyEnabled, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-header-add-disabled"));
    }

    private static QuizEditorHeaderBar Header(Window window) =>
        window.GetVisualDescendants().OfType<QuizEditorHeaderBar>().Single();

    private static SplitButton AddSplit(Window window) =>
        Header(window).FindControl<SplitButton>("AddQuestionSplitButton")
        ?? throw new AssertionException("AddQuestionSplitButton should be in the header.");

    private static MenuItem MenuItem(QuizEditorHeaderBar header, string name) =>
        header.FindControl<MenuItem>(name)
        ?? throw new AssertionException($"Menu item «{name}» should be in the add split-button flyout.");

    private static Button PrimaryButton(SplitButton split) =>
        split.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_PrimaryButton");

    private static void OpenAddMenu(Window window)
    {
        var split = AddSplit(window);
        split.Flyout!.ShowAt(split);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Window window, Control control)
    {
        var center = new Point(Math.Max(control.Bounds.Width / 2, 8), Math.Max(control.Bounds.Height / 2, 8));
        var clickInWindow = control.TranslatePoint(center, window)
            ?? throw new AssertionException("Click point should map onto the window.");
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
