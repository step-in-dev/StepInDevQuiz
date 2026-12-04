using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TakingSettingsBadgeLayoutTests
{
    [AvaloniaTest]
    public void TakingModeChips_RemeasureWhenModeAndTimeLimitChange()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Индикаторы настроек", prompt: "Проверка")
            with
            {
                Mode = QuizMode.Practice
            });
        host.Editor.TimeLimitMinutes = 25;

        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var modeBadge = editor.FindControl<Button>("ModeBadge")
            ?? throw new AssertionException("ModeBadge should be present");
        var timeBadge = editor.FindControl<Button>("TimeLimitBadge")
            ?? throw new AssertionException("TimeLimitBadge should be present");

        Assert.That(host.Editor.ModeText, Is.EqualTo("Практика"));
        Assert.That(timeBadge.IsVisible, Is.False);

        host.Editor.SetModeCommand.Execute(QuizMode.Control);
        host.Editor.TimeLimitMinutes = 10;
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        Assert.That(frame, Is.Not.Null);

        Assert.That(host.Editor.ModeText, Is.EqualTo("Контроль"));
        Assert.That(host.Editor.TimeLimitText, Is.EqualTo("10 мин"));
        Assert.That(timeBadge.IsVisible, Is.True);

        Assert.That(modeBadge.Bounds.Width, Is.EqualTo(modeBadge.DesiredSize.Width).Within(0.5));
        Assert.That(timeBadge.Bounds.Width, Is.EqualTo(timeBadge.DesiredSize.Width).Within(0.5));
    }
}
