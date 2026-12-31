using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual and click-path evidence for the unified join-code / readiness header control.
/// Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs.
/// </summary>
[TestFixture]
public sealed class JoinCodeStatusScreenshots
{
    [AvaloniaTest]
    public async Task Quiz_Ready_ShowsJoinCodeAndCopiesOnClick()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Готовый тест", prompt: "Pick one"));
        var window = ScreenshotHosts.ShowEditor(host);
        string? copied = null;
        host.Editor.CopyTextAsync = text =>
        {
            copied = text;
            return Task.FromResult(true);
        };
        var status = Status(window);
        var codeButton = Named<Button>(status, "CodeButton");
        var notReady = Named<Button>(status, "NotReadyButton");
        var take = OpenInBrowser(window);

        Assert.That(host.Editor.IsReady, Is.True);
        Assert.That(codeButton.IsVisible, Is.True);
        Assert.That(notReady.IsVisible, Is.False);
        Assert.That(Named<TextBlock>(status, "CodeText").Text, Is.EqualTo(host.Editor.Code));
        Assert.That(ToolTip.GetTip(codeButton)?.ToString(), Is.EqualTo("Готов к прохождению · Копировать код"));
        Assert.That(take.IsEffectivelyEnabled, Is.True);
        Assert.That(codeButton.Command, Is.SameAs(host.Editor.CopyCodeCommand));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "join-code-status-quiz-ready"));

        Click(window, codeButton);
        await WaitForCopyAsync(host);

        Assert.That(copied, Is.EqualTo(host.Editor.Code));
        Assert.That(host.Notifier.Successes, Does.Contain("Код скопирован"));
    }

    [AvaloniaTest]
    public void Quiz_NotReady_SingleIssue_ShowsAmberPill()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz(title: "Черновик без вопросов"));
        var window = ScreenshotHosts.ShowEditor(host);
        var status = Status(window);
        var notReady = Named<Button>(status, "NotReadyButton");
        var take = OpenInBrowser(window);

        Assert.That(host.Editor.IsReady, Is.False);
        Assert.That(host.Editor.ReadinessIssueMessages, Has.Count.EqualTo(1));
        Assert.That(Named<Button>(status, "CodeButton").IsVisible, Is.False);
        Assert.That(notReady.IsVisible, Is.True);
        Assert.That(Named<TextBlock>(status, "NotReadyLabel").Text, Is.EqualTo("Не готов"));
        Assert.That(ToolTip.GetTip(notReady)?.ToString(), Is.EqualTo(host.Editor.ReadinessIssueMessages[0]));
        Assert.That(take.IsEffectivelyEnabled, Is.False);
        Assert.That(ToolTip.GetShowOnDisabled(take), Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "join-code-status-quiz-not-ready"));
    }

    [AvaloniaTest]
    public void Quiz_NotReady_MultipleIssues_OpensFlyoutAndWarnsQuestionCard()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Черновик", prompt: string.Empty, markCorrect: false));
        var window = ScreenshotHosts.ShowEditor(host);
        var status = Status(window);
        var notReady = Named<Button>(status, "NotReadyButton");
        var issues = host.Editor.ReadinessIssueMessages;

        Assert.That(issues, Has.Count.GreaterThan(1));
        Assert.That(Named<TextBlock>(status, "NotReadyLabel").Text, Is.EqualTo($"Не готов · {issues.Count}"));
        Assert.That(
            ToolTip.GetTip(notReady)?.ToString(),
            Is.EqualTo($"{issues[0]}\n…и ещё {issues.Count - 1} — нажмите для списка"));
        Assert.That(OpenInBrowser(window).IsEffectivelyEnabled, Is.False);

        var card = window.GetVisualDescendants()
            .OfType<Border>()
            .Single(border => border.Classes.Contains("question-card") && border.Classes.Contains("hasIssues"));
        Assert.That(SolidColor(card.BorderBrush), Is.EqualTo(WarningColor(window)));

        Click(window, notReady);
        Assert.That(notReady.Flyout!.IsOpen, Is.True);
        var flyoutTexts = FlyoutTexts(notReady);
        Assert.That(flyoutTexts, Does.Contain("Не готов к прохождению"));
        foreach (var issue in issues)
        {
            Assert.That(flyoutTexts, Does.Contain(issue));
        }

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "join-code-status-quiz-flyout"));
    }

    [AvaloniaTest]
    public void Quiz_FixingLastIssue_ClosesFlyoutAndRestoresJoinCode()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Почти готов", prompt: string.Empty));
        var window = ScreenshotHosts.ShowEditor(host);
        var status = Status(window);
        var notReady = Named<Button>(status, "NotReadyButton");
        var codeButton = Named<Button>(status, "CodeButton");

        Assert.That(host.Editor.IsReady, Is.False);
        Click(window, notReady);
        Assert.That(notReady.Flyout!.IsOpen, Is.True);

        host.Editor.Questions[0].Prompt = "Pick one";
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.IsReady, Is.True);
        Assert.That(notReady.Flyout.IsOpen, Is.False);
        Assert.That(notReady.IsVisible, Is.False);
        Assert.That(codeButton.IsVisible, Is.True);
        Assert.That(OpenInBrowser(window).IsEffectivelyEnabled, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "join-code-status-quiz-became-ready"));
    }

    [AvaloniaTest]
    public async Task Typing_NotReady_ShowsSameAmberPillAndFlyout()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Черновик",
            TypingLanguage.Ru,
            "Hi",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        var editorView = window.GetVisualDescendants().OfType<TypingTextEditorView>().Single();
        var status = Status(window);
        var notReady = Named<Button>(status, "NotReadyButton");
        var take = OpenInBrowser(editorView);

        Assert.That(editor.IsReady, Is.False);
        Assert.That(editor.ReadinessIssues, Has.Count.GreaterThan(1));
        Assert.That(Named<Button>(status, "CodeButton").IsVisible, Is.False);
        Assert.That(notReady.IsVisible, Is.True);
        Assert.That(Named<TextBlock>(status, "NotReadyLabel").Text, Is.EqualTo($"Не готов · {editor.ReadinessIssues.Count}"));
        Assert.That(take.IsEffectivelyEnabled, Is.False);
        Assert.That(ToolTip.GetShowOnDisabled(take), Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "join-code-status-typing-not-ready"));

        Click(window, notReady);
        Assert.That(notReady.Flyout!.IsOpen, Is.True);
        var flyoutTexts = FlyoutTexts(notReady);
        foreach (var issue in editor.ReadinessIssues)
        {
            Assert.That(flyoutTexts, Does.Contain(issue));
        }

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "join-code-status-typing-flyout"));
    }

    [AvaloniaTest]
    public async Task Typing_BuiltIn_ShowsJoinCode()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(host.Shell.TypingWorkspace.FindBuiltInNode("ru-warmup-01")!);
        await WaitForEditor(host);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        var status = Status(window);

        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.That(editor.IsReady, Is.True);
        Assert.That(Named<Button>(status, "CodeButton").IsVisible, Is.True);
        Assert.That(Named<Button>(status, "NotReadyButton").IsVisible, Is.False);
        Assert.That(Named<TextBlock>(status, "CodeText").Text, Is.EqualTo(editor.Code));
        var editorView = window.GetVisualDescendants().OfType<TypingTextEditorView>().Single();
        Assert.That(OpenInBrowser(editorView).IsEffectivelyEnabled, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "join-code-status-typing-ready"));
    }

    private static JoinCodeStatusButton Status(Window window) =>
        window.GetVisualDescendants().OfType<JoinCodeStatusButton>().Single();

    private static T Named<T>(Control root, string name)
        where T : Control =>
        root.FindControl<T>(name)
        ?? throw new AssertionException($"{name} should be in JoinCodeStatusButton.");

    private static Button OpenInBrowser(Control root) =>
        root.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => ToolTip.GetTip(button)?.ToString() == "Открыть в браузере");

    private static List<string> FlyoutTexts(Button notReady)
    {
        var flyout = notReady.Flyout as Flyout
            ?? throw new AssertionException("Not-ready button should host a Flyout.");
        var content = flyout.Content as Control
            ?? throw new AssertionException("Flyout content should be a control.");
        return content.GetVisualDescendants()
            .OfType<TextBlock>()
            .Select(block => block.Text ?? string.Empty)
            .Where(text => text.Length > 0)
            .ToList();
    }

    private static Color WarningColor(Window window) =>
        SolidColor(window.FindResource("AppWarningBrush") as IBrush);

    private static Color SolidColor(IBrush? brush) =>
        brush is ISolidColorBrush solid
            ? solid.Color
            : throw new AssertionException("Brush should be a solid color.");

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

    private static async Task WaitForCopyAsync(EditorTestHost host)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (host.Notifier.Successes.Contains("Код скопирован"))
            {
                return;
            }

            await Task.Delay(25);
        }
    }

    private static async Task WaitForEditor(EditorTestHost host)
    {
        for (var i = 0; i < 20; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (host.Shell.TypingWorkspace.SelectedRightPane is TypingTextEditorViewModel)
            {
                return;
            }

            await Task.Delay(25);
        }
    }
}
