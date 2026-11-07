using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TakingSettingsBadgeLayoutTests
{
    [AvaloniaTest]
    public void TakingSettingsBadges_RemeasureWhenSourceAndValueChange()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Индикаторы настроек", prompt: "Проверка"));
        host.Editor.OverrideTakingSettings = true;
        host.Editor.CollectStudentInfo = false;
        host.Editor.HasTimeLimit = false;

        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var studentBadge = editor.FindControl<Border>("StudentInfoBadge")
            ?? throw new AssertionException("StudentInfoBadge should be present");
        var timeBadge = editor.FindControl<Border>("TimeLimitBadge")
            ?? throw new AssertionException("TimeLimitBadge should be present");
        var studentSource = editor.FindControl<TextBlock>("StudentInfoSourceText")
            ?? throw new AssertionException("StudentInfoSourceText should be present");
        var timeSource = editor.FindControl<TextBlock>("TimeLimitSourceText")
            ?? throw new AssertionException("TimeLimitSourceText should be present");

        var overrideTimeWidth = timeBadge.Bounds.Width;
        Assert.That(host.Editor.EffectiveTimeLimitText, Is.EqualTo("Без лимита"));
        Assert.That(host.Editor.EffectiveStudentInfoSourceText, Is.EqualTo("этот тест"));

        host.Editor.OverrideTakingSettings = false;
        host.Shell.ApplyTakingPreferences(new TakingPreferences(
            CollectStudentInfo: true,
            TimeLimitMinutes: 10,
            ForwardOnly: true));
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        Assert.That(frame, Is.Not.Null);

        Assert.That(host.Editor.EffectiveStudentInfoText, Is.EqualTo("ФИО"));
        Assert.That(host.Editor.EffectiveTimeLimitText, Is.EqualTo("10 мин"));
        Assert.That(host.Editor.EffectiveStudentInfoSourceText, Is.EqualTo("все тесты"));

        Assert.That(
            studentSource.Bounds.Width,
            Is.GreaterThanOrEqualTo(studentSource.DesiredSize.Width - 0.5),
            "Source label should not clip «все тесты» after shrinking from quiz override.");
        Assert.That(
            timeSource.Bounds.Width,
            Is.GreaterThanOrEqualTo(timeSource.DesiredSize.Width - 0.5),
            "Time source label should not clip «все тесты» after shrinking from quiz override.");
        Assert.That(studentBadge.Bounds.Width, Is.EqualTo(studentBadge.DesiredSize.Width).Within(0.5));
        Assert.That(timeBadge.Bounds.Width, Is.EqualTo(timeBadge.DesiredSize.Width).Within(0.5));
        Assert.That(
            timeBadge.Bounds.Width,
            Is.LessThan(overrideTimeWidth - 4),
            "Time badge should shrink when «Без лимита» becomes «10 мин».");
    }
}
