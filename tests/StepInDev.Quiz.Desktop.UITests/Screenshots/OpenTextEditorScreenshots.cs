using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

[TestFixture]
public sealed class OpenTextEditorScreenshots
{
    [AvaloniaTest]
    public void Editor_OpenTextModeTooltipShowsAllModes()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.OpenTextQuiz(
                title: "Подсказка режимов проверки",
                prompt: "Столица Франции?"));
        var window = ScreenshotHosts.ShowEditor(host);

        var openTextControl = window.GetVisualDescendants()
            .OfType<OpenTextEditorControl>()
            .Single();
        var selector = openTextControl.FindControl<StackPanel>("OpenTextModeSelector")
            ?? throw new AssertionException("OpenTextModeSelector should be present");

        var tip = ToolTip.GetTip(selector) as StackPanel
            ?? throw new AssertionException("OpenTextModeSelector tip should be a StackPanel");
        var tipText = string.Join(
            "\n\n",
            tip.Children.OfType<TextBlock>().Select(ScreenshotHosts.InlineText));

        Assert.That(
            tipText,
            Does.Contain("Режим «Текст»")
                .And.Contain("Режим «Число»")
                .And.Contain("Режим «Вывод программы»")
                .And.Contain("«ё» и «е»")
                .And.Contain("42 = 42,0 = 42.0")
                .And.Contain("многострочное моноширинное поле"));

        ToolTip.SetPlacement(selector, PlacementMode.BottomEdgeAlignedRight);
        ToolTip.SetIsOpen(selector, true);
        Dispatcher.UIThread.RunJobs();

        Assert.That(ToolTip.GetIsOpen(selector), Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-open-text-mode-tooltip"));
    }
}
