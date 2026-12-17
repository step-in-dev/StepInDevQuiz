using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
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
        var pasteItem = MenuItem(header, "PasteQuestionMenuItem");
        Assert.That(pasteItem.IsEffectivelyEnabled, Is.False);
        Assert.That(ToolTip.GetShowOnDisabled(pasteItem), Is.False);
        var pasteIcon = MenuIcon(pasteItem);
        Assert.That(
            SolidColor(pasteIcon.Foreground),
            Is.EqualTo(DisabledIconColor(window)),
            "Disabled «Вставить вопрос» icon should use the same dim foreground as other quiet icons.");
        Assert.That(pasteIcon.Opacity, Is.EqualTo(0.8).Within(0.01));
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
        Assert.That(ToolTip.GetTip(pasteItem)?.ToString(), Is.EqualTo("Вставить: «Pick one»"));

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-header-add-menu-paste-enabled"));

        Click(window, pasteItem);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        Assert.That(host.Editor.Questions[1].Id, Is.Not.EqualTo(source.Id));
        Assert.That(host.Editor.Questions[1].Prompt, Is.EqualTo(source.Prompt));
        Assert.That(AddSplit(window).Flyout!.IsOpen, Is.False);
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
        Assert.That(ToolTip.GetShowOnDisabled(split), Is.True);
        Assert.That(
            ToolTip.GetTip(split)?.ToString(),
            Is.EqualTo($"Достигнут лимит вопросов ({QuizLimits.MaxQuestionsPerQuiz})"));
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
        NamedPart(split, "PART_PrimaryButton");

    private static Button SecondaryButton(SplitButton split) =>
        NamedPart(split, "PART_SecondaryButton");

    private static Button NamedPart(SplitButton split, string name) =>
        split.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name);

    private static void OpenAddMenu(Window window)
    {
        var split = AddSplit(window);
        var editor = split.DataContext as QuizEditorViewModel
            ?? throw new AssertionException("Add split-button should bind to QuizEditorViewModel.");
        var before = editor.Questions.Count;
        Click(window, SecondaryButton(split));
        Assert.That(split.Flyout!.IsOpen, Is.True, "Chevron half should open the add menu.");
        Assert.That(editor.Questions, Has.Count.EqualTo(before), "Chevron click must not add a question.");
    }

    private static PathIcon MenuIcon(MenuItem item) =>
        item.GetVisualDescendants().OfType<PathIcon>().FirstOrDefault()
        ?? item.Icon as PathIcon
        ?? throw new AssertionException($"{item.Name} should show a PathIcon.");

    private static Color DisabledIconColor(Window window) =>
        SolidColor(window.FindResource("AppIconDisabledForegroundBrush") as IBrush);

    private static Color SolidColor(IBrush? brush) =>
        brush is ISolidColorBrush solid
            ? solid.Color
            : throw new AssertionException("Icon foreground should be a solid color brush.");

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
