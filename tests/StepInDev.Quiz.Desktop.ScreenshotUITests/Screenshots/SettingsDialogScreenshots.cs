using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual evidence for desktop UI changes. Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs;
/// add or adjust a scenario for the screen you changed.
/// </summary>
[TestFixture]
public sealed class SettingsDialogScreenshots
{
    [AvaloniaTest]
    public async Task NewQuizSettingsDialog()
    {
        await using var host = await ScreenshotHosts.NewQuizSettingsScreenshotHost.CreateAsync();
        var window = new NewQuizSettingsWindow
        {
            DataContext = host.ViewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.Width, Is.EqualTo(560));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "new-quiz-settings-dialog"));
    }

    [AvaloniaTest]
    public async Task NewQuizSettingsDialog_LongScaleNameDropdown()
    {
        var longName = "Новая шкала Новая шкала Новая шкала Новая шкала Новая шкала";
        await using var host = await ScreenshotHosts.NewQuizSettingsScreenshotHost.CreateAsync(
            FakeMarkScaleService.Starter(isDefault: false),
            new MarkScaleContent(
                Guid.Parse("e5555555-5555-4555-8555-555555555555"),
                "fff",
                [
                    new MarkScaleBand(0, "2"),
                    new MarkScaleBand(50, "5")
                ]),
            new MarkScaleContent(
                Guid.Parse("b2222222-2222-4222-8222-222222222222"),
                "jjj",
                [
                    new MarkScaleBand(0, "2"),
                    new MarkScaleBand(50, "5")
                ]),
            new MarkScaleContent(
                Guid.Parse("c3333333-3333-4333-8333-333333333333"),
                longName,
                [
                    new MarkScaleBand(0, "2"),
                    new MarkScaleBand(50, "5")
                ],
                IsDefaultForNewQuizzes: true),
            new MarkScaleContent(
                Guid.Parse("d4444444-4444-4444-8444-444444444444"),
                "зачет/незачет",
                [
                    new MarkScaleBand(0, "незачет"),
                    new MarkScaleBand(50, "зачет")
                ]));
        var window = new NewQuizSettingsWindow
        {
            DataContext = host.ViewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var combo = window.FindControl<ComboBox>("MarkScaleComboBox")
            ?? throw new AssertionException("MarkScaleComboBox should be present");
        combo.IsDropDownOpen = true;
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.Width, Is.EqualTo(560));
        Assert.That(host.ViewModel.SelectedScale?.Name, Is.EqualTo(longName));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "new-quiz-settings-long-scale-dropdown"));
    }

    [AvaloniaTest]
    public async Task MarkScaleSettingsDialog_WithScales()
    {
        await using var host = await ScreenshotHosts.MarkScaleSettingsScreenshotHost.CreateAsync(
            FakeMarkScaleService.Starter(),
            new MarkScaleContent(
                Guid.Parse("b2222222-2222-4222-8222-222222222222"),
                "Пятибалльная",
                [
                    new MarkScaleBand(0, "2"),
                    new MarkScaleBand(40, "3"),
                    new MarkScaleBand(60, "4"),
                    new MarkScaleBand(80, "5")
                ]));
        var window = new MarkScaleSettingsWindow
        {
            Width = 780,
            Height = 560,
            DataContext = host.ViewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.ViewModel.Scales, Has.Count.EqualTo(2));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "mark-scale-settings-with-scales"));
    }

    [AvaloniaTest]
    public async Task MarkScaleSettingsDialog_Empty()
    {
        await using var host = await ScreenshotHosts.MarkScaleSettingsScreenshotHost.CreateAsync();
        var window = new MarkScaleSettingsWindow
        {
            Width = 780,
            Height = 560,
            DataContext = host.ViewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.ViewModel.HasNoScales, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "mark-scale-settings-empty"));
    }
}
