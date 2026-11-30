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
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;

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
    public void Editor_ReadyMultipleChoiceQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.MultipleChoiceQuiz(
                title: "Несколько вариантов",
                prompt: "Выберите все верные утверждения"));
        var window = ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-multiple-choice"));
    }

    [AvaloniaTest]
    public void Editor_ReadyOrderQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.OrderQuiz(
                title: "По порядку",
                prompt: "Расставьте шаги алгоритма"));
        var window = ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-order"));
    }

    [AvaloniaTest]
    public void Editor_ReadyMatchingQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.MatchingQuiz(
                title: "Соответствие",
                prompt: "Соотнесите термин и определение"));
        var window = ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-matching"));
    }

    [AvaloniaTest]
    public void Editor_ReadyOpenTextQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.OpenTextQuiz(
                title: "Открытый вопрос",
                prompt: "Столица Франции?"));
        var window = ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-open-text"));
    }

    [AvaloniaTest]
    public void Shell_SaveStatusOnServerToolbar()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Сохранение в панели сервера", prompt: "Проверка индикатора"));
        host.Shell.BeginSaving();
        var window = new MainWindow
        {
            Width = 1100,
            Height = 720,
            DataContext = host.Shell
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.SaveStatusText, Is.EqualTo("Сохранение…"));
        Assert.That(host.Shell.IsSaveStatusHidden, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-save-status-saving"));

        host.Shell.MarkSaveFailed(new InvalidOperationException("Не удалось сохранить тест."));
        Assert.That(host.Shell.SaveStatusText, Is.EqualTo("Не сохранено"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-save-status-failed"));
    }

    [AvaloniaTest]
    public void Editor_TakingModeChips_Control()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Режим контроль", prompt: "Проверка строки вкладок")
            with
            {
                Mode = QuizMode.Control,
                TimeLimitMinutes = 15,
                MarkScaleId = FakeMarkScaleService.Starter().Id
            });
        var window = ShowEditor(host);

        Assert.That(host.Editor.IsControlMode, Is.True);
        Assert.That(host.Editor.ModeText, Is.EqualTo("Контроль"));
        Assert.That(host.Editor.TimeLimitText, Is.EqualTo("15 мин"));
        Assert.That(host.Editor.QuestionShuffleText, Is.EqualTo("Все"));
        Assert.That(host.Editor.MarkScaleText, Is.EqualTo("Десятибалльная"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-taking-mode-chips-control"));
    }

    [AvaloniaTest]
    public void Editor_TakingModeChips_MarkScaleFlyoutOpen()
    {
        var starter = FakeMarkScaleService.Starter();
        var longName = new MarkScaleContent(
            Guid.NewGuid(),
            "Новая шкала Новая шкала Новая шкала Новая шкала Новая шкала",
            [
                new MarkScaleBand(0, "2"),
                new MarkScaleBand(50, "5")
            ]);
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Шкала", prompt: "Проверка флаяута")
            with
            {
                Mode = QuizMode.Control,
                MarkScaleId = starter.Id
            });
        host.Shell.MarkScales = [starter, longName];
        host.Editor.SyncMarkScaleAfterLibraryReload(host.Shell.MarkScales);
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var badge = editor.FindControl<Button>("MarkScaleBadge")
            ?? throw new AssertionException("MarkScaleBadge should be present");
        badge.Flyout?.ShowAt(badge);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.MarkScaleText, Is.EqualTo("Десятибалльная"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-taking-mode-chips-mark-scale-flyout"));
    }

    [AvaloniaTest]
    public void Editor_MarkScaleFlyout_ShowsScaleAddedAfterFirstOpen()
    {
        var starter = FakeMarkScaleService.Starter();
        var added = new MarkScaleContent(
            Guid.NewGuid(),
            "Пятибалльная",
            [
                new MarkScaleBand(0, "2"),
                new MarkScaleBand(40, "3"),
                new MarkScaleBand(60, "4"),
                new MarkScaleBand(80, "5")
            ]);
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Шкала", prompt: "Обновление флаяута")
            with
            {
                Mode = QuizMode.Control,
                MarkScaleId = starter.Id
            });
        host.Shell.MarkScales = [starter];
        host.Editor.SyncMarkScaleAfterLibraryReload(host.Shell.MarkScales);
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var badge = editor.FindControl<Button>("MarkScaleBadge")
            ?? throw new AssertionException("MarkScaleBadge should be present");
        var flyout = badge.Flyout as MenuFlyout
            ?? throw new AssertionException("MarkScaleBadge should use MenuFlyout");

        flyout.ShowAt(badge);
        Dispatcher.UIThread.RunJobs();
        flyout.Hide();
        Dispatcher.UIThread.RunJobs();

        host.Shell.MarkScales = [starter, added];
        host.Editor.SyncMarkScaleAfterLibraryReload(host.Shell.MarkScales);
        Dispatcher.UIThread.RunJobs();

        flyout.ShowAt(badge);
        Dispatcher.UIThread.RunJobs();

        Assert.That(
            host.Editor.MarkScaleMenuItems.Any(item => item.ScaleId == added.Id),
            Is.True);
        Assert.That(
            flyout.Items.OfType<MarkScaleMenuItem>().Any(item => item.ScaleId == added.Id),
            Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-mark-scale-flyout-after-library-add"));
    }

    [AvaloniaTest]
    public void Editor_TakingModeChips_Practice()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Режим практика", prompt: "Проверка строки вкладок")
            with
            {
                Mode = QuizMode.Practice
            });
        var window = ShowEditor(host);

        Assert.That(host.Editor.IsPracticeMode, Is.True);
        Assert.That(host.Editor.ModeText, Is.EqualTo("Практика"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-taking-mode-chips-practice"));
    }

    [AvaloniaTest]
    public void Editor_TakingModeChips_ModeTooltipShowsBothModes()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Подсказка режима", prompt: "Проверка")
            with
            {
                Mode = QuizMode.Practice
            });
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
        var tip = ToolTip.GetTip(modeBadge) as StackPanel
            ?? throw new AssertionException("ModeBadge tip should be a StackPanel");
        var tipText = string.Join(
            "\n\n",
            tip.Children.OfType<TextBlock>().Select(InlineText));
        Assert.That(
            tipText,
            Does.Contain("Режим «Контроль»")
                .And.Contain("Режим «Практика»")
                .And.Contain("сбор результатов")
                .And.Contain("без сбора результатов и таймера")
                .And.Contain("вопросы в исходном порядке"));

        ToolTip.SetPlacement(modeBadge, PlacementMode.Bottom);
        ToolTip.SetIsOpen(modeBadge, true);
        Dispatcher.UIThread.RunJobs();
        Assert.That(ToolTip.GetIsOpen(modeBadge), Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-taking-mode-chips-mode-tooltip"));
    }

    [AvaloniaTest]
    public void Editor_TakingModeChips_QuestionShuffleTooltipShowsAllOptions()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Подсказка перемешивания", prompt: "Проверка")
            with
            {
                Mode = QuizMode.Control
            });
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var shuffleBadge = editor.FindControl<Button>("QuestionShuffleBadge")
            ?? throw new AssertionException("QuestionShuffleBadge should be present");
        Assert.That(shuffleBadge.IsVisible, Is.True);

        var flyout = shuffleBadge.Flyout as MenuFlyout
            ?? throw new AssertionException("QuestionShuffleBadge flyout should be a MenuFlyout");
        var menuHeaders = flyout.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToArray();
        Assert.That(menuHeaders, Is.EqualTo(ExpectedQuestionShuffleMenuHeaders));
        Assert.That(host.Editor.QuestionShuffleText, Is.EqualTo("Все"));

        var tip = ToolTip.GetTip(shuffleBadge) as StackPanel
            ?? throw new AssertionException("QuestionShuffleBadge tip should be a StackPanel");
        var tipText = string.Join(
            "\n\n",
            tip.Children.OfType<TextBlock>().Select(InlineText));
        Assert.That(
            tipText,
            Does.Contain("Режим «Как есть»")
                .And.Contain("Режим «По баллам»")
                .And.Contain("Режим «Все»")
                .And.Contain("вопросы в исходном порядке")
                .And.Contain("внутри групп с одинаковыми баллами")
                .And.Contain("перемешивание всех вопросов"));

        ToolTip.SetPlacement(shuffleBadge, PlacementMode.Bottom);
        ToolTip.SetIsOpen(shuffleBadge, true);
        Dispatcher.UIThread.RunJobs();
        Assert.That(ToolTip.GetIsOpen(shuffleBadge), Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-taking-mode-chips-shuffle-tooltip"));
    }

    [AvaloniaTest]
    public void Editor_TakingModeChips_TimeFlyoutOpen()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Лимит времени", prompt: "Проверка флаяута")
            with
            {
                TimeLimitMinutes = 20
            });
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var timeBadge = editor.FindControl<Button>("TimeLimitBadge")
            ?? throw new AssertionException("TimeLimitBadge should be present");
        timeBadge.Flyout?.ShowAt(timeBadge);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.TimeLimitText, Is.EqualTo("20 мин"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-taking-mode-chips-time-flyout"));
    }

    [AvaloniaTest]
    public async Task NewQuizSettingsDialog()
    {
        await using var host = await NewQuizSettingsScreenshotHost.CreateAsync();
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
        await using var host = await NewQuizSettingsScreenshotHost.CreateAsync(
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
        await using var host = await MarkScaleSettingsScreenshotHost.CreateAsync(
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
        await using var host = await MarkScaleSettingsScreenshotHost.CreateAsync();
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

    [AvaloniaTest]
    public void Editor_LongPromptAndChoiceMaxHeight()
    {
        var longPrompt = string.Join(
            Environment.NewLine,
            Enumerable.Range(1, 16).Select(i => $"Строка вопроса {i}: длинный текст, чтобы проверить MaxHeight поля."));
        var longChoice = string.Join(
            Environment.NewLine,
            Enumerable.Range(1, 12).Select(i => $"Строка варианта {i}: ещё длинный текст для ограничения высоты."));

        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Длинные поля", prompt: longPrompt));
        var question = host.Editor.Questions[0];
        question.Choices[0].Text = longChoice;
        question.Choices[1].Text = "Короткий";

        var window = ShowEditor(host);
        var promptBox = window.GetVisualDescendants().OfType<TextBox>()
            .First(box => box.Classes.Contains("question-prompt"));
        var choiceBox = window.GetVisualDescendants().OfType<Border>()
            .Where(border => border.Classes.Contains("choice-row"))
            .SelectMany(border => border.GetVisualDescendants().OfType<TextBox>())
            .First(box => box.Text == longChoice);

        Assert.That(promptBox.Bounds.Height, Is.LessThanOrEqualTo(400.5));
        Assert.That(choiceBox.Bounds.Height, Is.LessThanOrEqualTo(160.5));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-long-prompt-choice-max-height"));
    }

    [AvaloniaTest]
    public void Workspace_ToolbarQuietIcons()
    {
        using var host = new EditorTestHost();
        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-toolbar-quiet-icons"));
    }

    [AvaloniaTest]
    public void Workspace_TreePaneSplitter()
    {
        using var host = new EditorTestHost();
        var window = new Window
        {
            Width = 960,
            Height = 640,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-tree-pane-splitter"));
    }

    [AvaloniaTest]
    public void Workspace_TreeLongNamesEllipsis()
    {
        using var host = new EditorTestHost();
        QuizTreeTrimmedToolTipTests.SeedTree(host.Workspace);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-tree-long-names-ellipsis"));
    }

    [AvaloniaTest]
    public void Results_NameColumnSplitter()
    {
        using var host = new EditorTestHost();
        // Standalone panel with no selected quiz so poll sync does not wipe seeded rows.
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var openedAt = new DateTimeOffset(2026, 10, 31, 8, 0, 0, TimeSpan.Zero);
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Иванов Иван",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(4),
            Correct: 1,
            Total: 5,
            FocusLossCount: 0,
            ClientIpAddress: "192.168.1.10")));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Петрова Анна Сергеевна",
            QuizAttemptStatus.Opened,
            openedAt.AddMinutes(10),
            SubmittedAt: null,
            Correct: 0,
            Total: 5,
            FocusLossCount: 2,
            ClientIpAddress: "192.168.1.20")));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Сидоров Пётр",
            QuizAttemptStatus.Submitted,
            openedAt.AddMinutes(20),
            openedAt.AddMinutes(28),
            Correct: 4,
            Total: 5,
            FocusLossCount: 5,
            ClientIpAddress: "192.168.1.148")));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;

        var window = new Window
        {
            Width = 1100,
            Height = 420,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.HasAttempts, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-name-column-splitter"));
    }

    [AvaloniaTest]
    public void Results_ErrorAnalysis()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        panel.ShowResultsChrome = true;
        panel.HasSubmittedAttempts = true;
        panel.HasAttempts = true;
        panel.ShowErrorAnalysis = true;
        panel.ErrorAnalysis.ApplyReport(new QuizAnalyticsReport(
            Guid.NewGuid(),
            "Арифметика",
            12,
            new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero),
            [
                new QuestionAnalytics(
                    first,
                    1,
                    """
                    Что выведет код?
                    ```python
                    print(5)
                    ```
                    | a | b |
                    | --- | --- |
                    | 1 | 2 |
                    """,
                    QuizTakingService.SingleChoiceType,
                    false,
                    12,
                    11,
                    4,
                    7,
                    1,
                    33,
                    Choices:
                    [
                        new ChoiceFrequency(Guid.NewGuid(), "4", true, 4, 33),
                        new ChoiceFrequency(Guid.NewGuid(), "5", false, 7, 58)
                    ]),
                new QuestionAnalytics(
                    Guid.NewGuid(),
                    2,
                    "Сопоставь функцию Python с её назначением.",
                    QuizTakingService.MatchingType,
                    false,
                    12,
                    7,
                    2,
                    5,
                    5,
                    17,
                    Matching: new MatchingAnalytics(
                    [
                        new MatchingTermAnalytics(
                            "str",
                            "преобразует значение в строку",
                            2,
                            5,
                            [new WrongTextFrequency("преобразует значение в число с плавающей точкой", 3)])
                    ])),
                new QuestionAnalytics(
                    Guid.NewGuid(),
                    3,
                    "Расставь строки программы так, чтобы она вывела 13.",
                    QuizTakingService.OrderType,
                    false,
                    12,
                    7,
                    2,
                    5,
                    5,
                    17,
                    Order: new OrderAnalytics(
                        ["a = 5", "b = a * 2", "c = b + 3", "print(c)"],
                        [new WrongSequenceFrequency(["print(c)", "c = b + 3", "a = 5"], 4)])),
                new QuestionAnalytics(
                    second,
                    4,
                    "Столица Франции?",
                    QuizTakingService.OpenTextType,
                    false,
                    12,
                    10,
                    8,
                    2,
                    2,
                    67,
                    OpenText: new OpenTextAnalytics(
                        "Париж",
                        [new WrongTextFrequency("Лион", 2)],
                        0))
            ]));

        var window = new Window
        {
            Width = 1100,
            Height = 620,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.IsErrorAnalysisVisible, Is.True);
        Assert.That(panel.ErrorAnalysis.HasQuestions, Is.True);
        Assert.That(
            panel.ErrorAnalysis.Questions[0].PromptPreview,
            Is.EqualTo("Что выведет код? print(5) a b 1 2"));
        Assert.That(
            panel.ErrorAnalysis.Questions[0].CountsText,
            Is.EqualTo("33% верно · Верно 4 · Неверно 7 · Без ответа 1"));
        Assert.That(
            panel.ErrorAnalysis.Questions[1].PromptPreview,
            Is.EqualTo("Сопоставь функцию Python с её назначением."));
        Assert.That(
            panel.ErrorAnalysis.Questions[2].PromptPreview,
            Is.EqualTo("Расставь строки программы так, чтобы она вывела 13."));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-error-analysis"));
    }

    [AvaloniaTest]
    public void Results_AnswersWindowLongMatchingWraps()
    {
        using var host = new EditorTestHost();
        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 16, 27, TimeSpan.Zero);
        var questionId = Guid.NewGuid();
        var pairA = Guid.NewGuid();
        var pairB = Guid.NewGuid();
        var pairC = Guid.NewGuid();
        var pairD = Guid.NewGuid();

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Робот",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Соотнесите понятия Робот, поле, обстановка и клетка с рисунком домика с их определениями.",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(pairA, "Робот", false, "синий квадрат, который перемещается по полю из клеток"),
                        new QuizSnapshotChoice(pairB, "поле", false, "место, разбитое на клетки"),
                        new QuizSnapshotChoice(pairC, "обстановка", false, "поле вместе с Роботом"),
                        new QuizSnapshotChoice(pairD, "клетка с рисунком домика", false, "место, куда приходит Робот в конце выполнения программы")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [pairA, pairB, pairC, pairD], null)]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            System.Text.Json.JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            System.Text.Json.JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            System.Text.Json.JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            detail.Id,
            "hhh",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(1),
            Correct: 1,
            Total: 24,
            FocusLossCount: 0,
            ClientIpAddress: "10.0.0.5",
            ProgressUpdatedAt: openedAt.AddMinutes(1)));
        var viewModel = new QuizAttemptAnswersViewModel(
            row,
            (_, _) => Task.FromResult(detail));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.Items, Has.Count.EqualTo(1));
        Assert.That(viewModel.Items[0].AnswerText, Does.Contain("приходит Робот"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-long-matching"));
    }

    [AvaloniaTest]
    public void Results_AnswersWindowKeepsPromptNewlines()
    {
        using var host = new EditorTestHost();
        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 16, 27, TimeSpan.Zero);
        var questionId = Guid.NewGuid();
        var prompt = "Что выведет программа?\n\n```\nprint(1)\nprint(2)\n```";

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Вывод",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    prompt,
                    QuestionType.OpenText,
                    "1\n2",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "1\n2")]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            System.Text.Json.JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            System.Text.Json.JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            System.Text.Json.JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            detail.Id,
            "hhh",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(1),
            Correct: 1,
            Total: 1,
            ProgressUpdatedAt: openedAt.AddMinutes(1)));
        var viewModel = new QuizAttemptAnswersViewModel(
            row,
            (_, _) => Task.FromResult(detail));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 480,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.Items, Has.Count.EqualTo(1));
        Assert.That(viewModel.Items[0].Prompt, Is.EqualTo(prompt));
        Assert.That(viewModel.Items[0].Prompt, Does.Contain('\n'));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-prompt-newlines"));
    }

    [AvaloniaTest]
    public void Results_AnswersWindowVerdictColors()
    {
        using var host = new EditorTestHost();
        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 16, 27, TimeSpan.Zero);
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var missingId = Guid.NewGuid();

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Столицы",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    correctId,
                    "Столица Франции?",
                    QuestionType.OpenText,
                    "Париж",
                    []),
                new QuizSnapshotQuestion(
                    wrongId,
                    "Столица Германии?",
                    QuestionType.OpenText,
                    "Берлин",
                    []),
                new QuizSnapshotQuestion(
                    missingId,
                    "Столица Италии?",
                    QuestionType.OpenText,
                    "Рим",
                    [])
            ]);
        var submission = new QuizSubmission(
            [
                new SubmittedAnswer(correctId, null, "Париж"),
                new SubmittedAnswer(wrongId, null, "Мюнхен")
            ]);
        var grade = new QuizGrade(
            1,
            3,
            [
                new QuestionGrade(correctId, true),
                new QuestionGrade(wrongId, false),
                new QuestionGrade(missingId, false)
            ]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            System.Text.Json.JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            System.Text.Json.JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            System.Text.Json.JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            detail.Id,
            "Иванов Иван",
            QuizAttemptStatus.Opened,
            openedAt,
            SubmittedAt: null,
            Correct: 1,
            Total: 3,
            ProgressUpdatedAt: openedAt.AddMinutes(1)));
        var viewModel = new QuizAttemptAnswersViewModel(
            row,
            (_, _) => Task.FromResult(detail));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 560,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.Items, Has.Count.EqualTo(3));
        Assert.That(viewModel.Items[0].Verdict, Is.EqualTo("верно"));
        Assert.That(viewModel.Items[1].Verdict, Is.EqualTo("неверно"));
        Assert.That(viewModel.Items[2].Verdict, Is.EqualTo(string.Empty));
        Assert.That(viewModel.StatusText, Is.EqualTo("В процессе"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-verdicts"));
    }

    [AvaloniaTest]
    public void Editor_ChoiceDragDropIndicator()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Порядок вариантов", prompt: "Перетащите вариант"));
        host.Editor.Questions[0].AddChoiceCommand.Execute(null);
        host.Editor.Questions[0].Choices[2].Text = "C";
        var (window, questionsList) = ShowEditorWithList(host);

        var slots = QuestionListHelpers.FindChoiceSlots(questionsList, questionIndex: 0);
        Assert.That(slots, Has.Count.EqualTo(3));

        var sourceContent = QuestionListHelpers.GetChoiceSlotContent(slots[0]);
        var sourceRow = sourceContent.Children.OfType<Border>()
            .First(border => border.Classes.Contains("choice-row"));
        sourceRow.Classes.Add("dragging");

        // Canonical between-items line: always "above" the later item (insertIndex = 1 → above B).
        slots[1].Classes.Set("dropAbove", true);
        var betweenAbove = QuestionListHelpers.GetChoiceSlotContent(slots[1]).Children.OfType<Border>()
            .First(border => border.Classes.Contains("above"));
        betweenAbove.IsVisible = true;
        Dispatcher.UIThread.RunJobs();

        Assert.That(sourceRow.Opacity, Is.EqualTo(0.5).Within(0.01));
        Assert.That(betweenAbove.IsVisible, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-choice-drag-indicator"));
    }

    [AvaloniaTest]
    public void Editor_MultipleChoiceQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.MultipleChoiceQuiz(
                title: "Несколько верных",
                prompt: "Отметьте все верные ответы"));
        var window = ShowEditor(host);

        Assert.That(host.Editor.Questions[0].IsMultipleChoice, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-multiple-choice"));
    }

    [AvaloniaTest]
    public void Editor_AddChoiceDisabledAtLimit()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Лимит вариантов", prompt: "Больше добавить нельзя"));
        var question = host.Editor.Questions[0];

        while (question.CanAddChoice)
        {
            question.AddChoiceCommand.Execute(null);
        }

        var window = ShowEditor(host);

        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MaxChoicesPerQuestion));
        Assert.That(question.AddChoiceCommand.CanExecute(null), Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-add-choice-disabled"));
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

    [AvaloniaTest]
    public void Editor_QuestionWithImage()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "С изображением", prompt: "Что изображено на рисунке?"));
        var window = ShowEditor(host);
        var question = host.Editor.Questions[0];

        // Small bitmap: StretchDirection=DownOnly must not upscale it to MaxHeight.
        using var preview = CreateSolidPreviewBitmap(96, 64);
        question.SetImageFromBitmapAsync(preview).GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();

        Assert.That(question.HasImage, Is.True);
        Assert.That(question.ImagePreview, Is.Not.Null);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-question-with-image"));
    }

    [AvaloniaTest]
    public void Editor_QuestionWithTallImage()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Высокое изображение", prompt: "Что изображено на рисунке?"));
        var window = ShowEditor(host);
        var question = host.Editor.Questions[0];

        using var preview = CreateSolidPreviewBitmap(320, 400);
        question.SetImageFromBitmapAsync(preview).GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();

        Assert.That(question.HasImage, Is.True);
        Assert.That(question.ImagePreview, Is.Not.Null);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-question-with-tall-image"));
    }

    [AvaloniaTest]
    public void Editor_PromptTextSelection()
    {
        const string prompt = "Выделите часть этого текста — выделение должно быть светлым";
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Выделение текста", prompt: prompt));
        var window = ShowEditor(host);

        var promptBox = window.GetVisualDescendants().OfType<TextBox>()
            .First(box => box.Classes.Contains("question-prompt"));
        promptBox.Focus();
        promptBox.SelectionStart = 0;
        promptBox.SelectionEnd = prompt.IndexOf('—', StringComparison.Ordinal);
        Dispatcher.UIThread.RunJobs();

        Assert.That(promptBox.SelectedText, Is.Not.Empty);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-prompt-text-selection"));
    }

    [AvaloniaTest]
    public void CreateVariantDialog_Idle()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Дроби", prompt: "Какое равно половине?"));
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби")
        {
            MaterialsFolderPath = "/home/teacher/materials"
        };
        var window = new CreateVariantWindow
        {
            Width = 640,
            Height = 360,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "create-variant-dialog"));
    }

    [AvaloniaTest]
    public void GenerateQuizDialog_Idle()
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

        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(window.PromptBox));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-quiz-dialog-idle"));
    }

    [AvaloniaTest]
    public void GenerateQuizDialog_Busy()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell)
        {
            Prompt = "Эквивалентные дроби"
        };
        viewModel.GenerateOverride = async (_, progress, cancellationToken) =>
        {
            progress?.Report(LlmToolActivity.FromCall("read_file", """{"path":"notes.md"}"""));
            progress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.StudyingFindings));
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        };
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        _ = viewModel.GenerateCommand.ExecuteAsync(null);
        UiPump.Until(
            () => viewModel.IsBusy
                && viewModel.CurrentActivity == LlmGenerationStatuses.StudyingFindings
                && viewModel.CurrentToolCall == "Вызов read_file notes.md",
            TimeSpan.FromSeconds(2));

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-quiz-dialog-busy"));

        _ = viewModel.RequestCloseAsync();
        UiPump.Until(() => !viewModel.IsBusy, TimeSpan.FromSeconds(2));
    }

    [AvaloniaTest]
    public void GenerateQuizDialog_LongPrompt()
    {
        using var host = new EditorTestHost();
        var lines = Enumerable.Range(1, 20)
            .Select(i => $"Строка {i}: эквивалентные дроби, упрощение и текстовые задачи");
        var viewModel = new GenerateQuizViewModel(host.Shell)
        {
            Prompt = string.Join(Environment.NewLine, lines)
        };
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-quiz-dialog-long-prompt"));
    }

    [AvaloniaTest]
    public void CreateVariantDialog_Busy()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Дроби", prompt: "Какое равно половине?"));
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби")
        {
            MaterialsFolderPath = "/home/teacher/materials"
        };
        viewModel.CreateOverride = async (_, _, progress, cancellationToken) =>
        {
            progress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.StudyingTask));
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        };
        var window = new CreateVariantWindow
        {
            Width = 640,
            Height = 420,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        _ = viewModel.CreateCommand.ExecuteAsync(null);
        UiPump.Until(
            () => viewModel.IsBusy && viewModel.CurrentActivity == LlmGenerationStatuses.StudyingTask,
            TimeSpan.FromSeconds(2));

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "create-variant-dialog-busy"));

        _ = viewModel.RequestCloseAsync();
        UiPump.Until(() => !viewModel.IsBusy, TimeSpan.FromSeconds(2));
    }

    [AvaloniaTest]
    public void GenerateCrosswordDialog_WordsAndCluesIdle()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateCrosswordViewModel(
            host.Shell,
            CrosswordGenerationMode.WordsAndClues,
            hasExistingText: true)
        {
            Prompt = "Информатика, 5 класс"
        };
        var window = new GenerateCrosswordWindow
        {
            Width = 640,
            Height = 560,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(window.PromptBox));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-crossword-dialog-words"));
    }

    [AvaloniaTest]
    public void GenerateCrosswordDialog_CluesOnlyIdle()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateCrosswordViewModel(
            host.Shell,
            CrosswordGenerationMode.CluesOnly,
            wordsNeedingClue: ["ПРОЦЕССОР", "МОНИТОР"]);
        var window = new GenerateCrosswordWindow
        {
            Width = 640,
            Height = 560,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(window.PromptBox));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-crossword-dialog-clues"));
    }

    [AvaloniaTest]
    public void GenerateCrosswordDialog_Busy()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateCrosswordViewModel(host.Shell, CrosswordGenerationMode.WordsAndClues)
        {
            Prompt = "Информатика"
        };
        viewModel.GenerateWordsOverride = async (_, progress, cancellationToken) =>
        {
            progress?.Report(LlmToolActivity.FromCall("read_file", """{"path":"notes.md"}"""));
            progress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.StudyingFindings));
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new GeneratedCrosswordWords("Информатика", []);
        };
        var window = new GenerateCrosswordWindow
        {
            Width = 640,
            Height = 560,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        _ = viewModel.GenerateCommand.ExecuteAsync(null);
        UiPump.Until(
            () => viewModel.IsBusy
                && viewModel.CurrentActivity == LlmGenerationStatuses.StudyingFindings
                && viewModel.CurrentToolCall == "Вызов read_file notes.md",
            TimeSpan.FromSeconds(2));

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-crossword-dialog-busy"));

        _ = viewModel.RequestCloseAsync();
        UiPump.Until(() => !viewModel.IsBusy, TimeSpan.FromSeconds(2));
    }

    [AvaloniaTest]
    public void Editor_QuestionRemovalMidFade()
    {
        using var host = new EditorTestHost(RemovalScreenshotQuiz());
        var (window, questionsList) = ShowEditorWithList(host);

        QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        UiPump.For(TimeSpan.FromMilliseconds(60));

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2), "Still animating — not removed yet");
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-question-removal-mid-fade"));

        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));
    }

    [AvaloniaTest]
    public void Editor_QuestionRestoredAfterUndo()
    {
        using var host = new EditorTestHost(RemovalScreenshotQuiz());
        var (window, questionsList) = ShowEditorWithList(host);
        var removedId = host.Editor.Questions[0].Id;

        QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();

        var restored = host.Editor.Questions.Single(q => q.Id == removedId);
        Assert.That(restored.IsJustMoved, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-question-restored-flash"));
    }

    private static readonly string[] ExpectedQuestionShuffleMenuHeaders =
        ["Как есть", "По баллам", "Все"];

    private static string InlineText(TextBlock block)
    {
        if (block.Inlines is { Count: > 0 } inlines)
        {
            return string.Concat(inlines.Select(InlineText));
        }

        return block.Text ?? string.Empty;
    }

    private static string InlineText(Inline inline) =>
        inline switch
        {
            Run run => run.Text ?? string.Empty,
            Span span => string.Concat(span.Inlines.Select(InlineText)),
            LineBreak => "\n",
            _ => string.Empty
        };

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

    private static (Window Window, ItemsControl QuestionsList) ShowEditorWithList(EditorTestHost host)
    {
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var questionsList = editor.FindControl<ItemsControl>("QuestionsList")
            ?? throw new AssertionException("QuestionsList should be present");
        return (window, questionsList);
    }

    private static QuizContent RemovalScreenshotQuiz() =>
        QuizContentFixtures.TwoQuestionsQuiz(
            title: "Удаление вопроса",
            firstPrompt: "Первый вопрос — его удалят",
            secondPrompt: "Второй вопрос останется на месте");

    private static Bitmap CreateSolidPreviewBitmap(int width, int height)
    {
        using var skBitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(skBitmap))
        {
            canvas.Clear(new SKColor(91, 141, 239));
        }

        using var image = SKImage.FromBitmap(skBitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        using var stream = new MemoryStream();
        data.SaveTo(stream);
        stream.Position = 0;
        return new Bitmap(stream);
    }

    private sealed class NewQuizSettingsScreenshotHost : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;

        private NewQuizSettingsScreenshotHost(
            ServiceProvider provider,
            MainViewModel shell,
            NewQuizSettingsViewModel viewModel)
        {
            _provider = provider;
            Shell = shell;
            ViewModel = viewModel;
        }

        public MainViewModel Shell { get; }

        public NewQuizSettingsViewModel ViewModel { get; }

        public static async Task<NewQuizSettingsScreenshotHost> CreateAsync(
            params MarkScaleContent[] scales)
        {
            var scaleList = scales.Length == 0
                ? [FakeMarkScaleService.Starter()]
                : scales;
            var provider = new ServiceCollection()
                .AddSingleton<INewQuizDefaultsStore>(new FakeNewQuizDefaultsStore(
                    new NewQuizDefaults(QuizMode.Control, 30)))
                .AddSingleton<IMarkScaleService>(new FakeMarkScaleService(scaleList))
                .BuildServiceProvider();
            var shell = new MainViewModel();
            shell.AttachServicesForTests(provider);
            shell.MarkScales = scaleList;
            var viewModel = new NewQuizSettingsViewModel(shell);
            await viewModel.LoadAsync();
            return new NewQuizSettingsScreenshotHost(provider, shell, viewModel);
        }

        public ValueTask DisposeAsync()
        {
            _provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    [AvaloniaTest]
    public void CrosswordDialog_SharedPrefixWords()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(1))
        {
            Title = "Кроссворд",
            InputText = string.Join(
                Environment.NewLine,
                "fff - dddd",
                "fff1 - dddd",
                "fff2 - dddd",
                "fff3 - dddd",
                "fff4 - dddd",
                "fff5 - dddd",
                "fff6 - dddd")
        };
        viewModel.GenerateCommand.Execute(null);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.IsStatusError, Is.False, () => viewModel.Status);
        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-shared-prefix"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_DigitsAndHyphen()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(4))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                "WIFI-6 - стандарт беспроводной связи",
                "I-9 - процессор Intel")
        };
        viewModel.GenerateCommand.Execute(null);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.HasLayout, Is.True, () => viewModel.Status);
        Assert.That(viewModel.Status, Does.Contain("Размещено"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-digits-hyphen"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_LongStatusIsCapped()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                Enumerable.Range(1, 20).Select(i => $"строка{i}"))
        };
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.IsStatusError, Is.True);
        var statusScroll = window.FindControl<ScrollViewer>("StatusScroll");
        Assert.That(statusScroll, Is.Not.Null);
        Assert.That(statusScroll!.Bounds.Height, Is.LessThanOrEqualTo(180));
        Assert.That(statusScroll.Bounds.Height, Is.GreaterThan(40));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-long-status"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_PlaceholderUsesHyphen()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42));

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(window.TitleBox));
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-placeholder"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_EmptyStatusFillsWords()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                "ПРОЦЕССОР — главная микросхема компьютера",
                "ПАМЯТЬ — устройство хранения данных",
                "ПРОГРАММА — набор инструкций",
                "МОНИТОР — устройство вывода изображения")
        };

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.HasStatus, Is.False);
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-empty-status"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_Generated()
    {
        using var host = new EditorTestHost();
        var viewModel = new CrosswordViewModel(host.Shell, folderId: null, () => new Random(42))
        {
            Title = "Информатика",
            InputText = string.Join(
                Environment.NewLine,
                "ПРОЦЕССОР — главная микросхема компьютера",
                "ПАМЯТЬ — устройство хранения данных",
                "ПРОГРАММА — набор инструкций",
                "МОНИТОР — устройство вывода изображения",
                "МЫШЬ — устройство ввода",
                "КЛАВИАТУРА — устройство ввода текста",
                "ФАЙЛ — именованная область данных",
                "СЕТЬ — связь между компьютерами",
                "БАЙТ — единица информации",
                "ЖЖЖ — слово без общих букв")
        };
        viewModel.GenerateCommand.Execute(null);

        var window = new CrosswordWindow
        {
            Width = 1040,
            Height = 720,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.HasLayout, Is.True);
        Assert.That(viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.ExportDocxCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.Status, Does.Contain("Размещено"));
        Assert.That(viewModel.Status, Does.Contain("Не удалось разместить: ЖЖЖ"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-generated"));
    }

    [AvaloniaTest]
    public void CrosswordDialog_SaveUnplacedConfirm()
    {
        var window = new ConfirmWindow
        {
            Title = CrosswordViewModel.UnplacedSaveConfirmTitle,
            Message = CrosswordViewModel.FormatUnplacedSaveConfirm(["ЖЖЖ"])
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(window.Title, Is.EqualTo("Сохранить"));
        Assert.That(window.Message, Does.Contain("ЖЖЖ"));
        Assert.That(window.Message, Does.Contain("не будут сохранены"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-dialog-save-unplaced-confirm"));
    }

    [AvaloniaTest]
    public void Shell_CrosswordSectionTabs()
    {
        using var host = new EditorTestHost();
        host.Shell.SelectedSection = WorkspaceSection.Crosswords;
        host.Shell.CurrentPage = host.Shell.CrosswordWorkspace;
        var window = new MainWindow
        {
            Width = 1100,
            Height = 720,
            DataContext = host.Shell
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.IsCrosswordsSection, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-crossword-section-tabs"));
    }

    [AvaloniaTest]
    public void CrosswordWorkspace_TreeLongNamesEllipsis()
    {
        using var host = new EditorTestHost();
        CrosswordTreeTrimmedToolTipTests.SeedTree(host.Shell.CrosswordWorkspace);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new CrosswordWorkspaceView { DataContext = host.Shell.CrosswordWorkspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-tree-long-names-ellipsis"));
    }

    [AvaloniaTest]
    public void CrosswordDetails_PreviewWithLetters()
    {
        using var host = new EditorTestHost();
        var generated = CrosswordGenerator.Generate(
            [
                new CrosswordEntry("КОТ", "животное"),
                new CrosswordEntry("ТОК", "электричество")
            ],
            new Random(1));
        var now = DateTimeOffset.UtcNow;
        var details = new CrosswordDetailsViewModel(
            host.Shell,
            host.Shell.CrosswordWorkspace,
            new CrosswordDetails(
                Guid.NewGuid(),
                "Информатика",
                JoinCode.Generate(),
                FolderId: null,
                generated.Layout,
                now,
                now));

        var window = new Window
        {
            Width = 640,
            Height = 480,
            Content = new CrosswordDetailsView { DataContext = details }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(details.Preview.HasLayout, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "crossword-details-preview"));
    }

    private sealed class MarkScaleSettingsScreenshotHost : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;

        private MarkScaleSettingsScreenshotHost(
            ServiceProvider provider,
            MarkScaleSettingsViewModel viewModel)
        {
            _provider = provider;
            ViewModel = viewModel;
        }

        public MarkScaleSettingsViewModel ViewModel { get; }

        public static async Task<MarkScaleSettingsScreenshotHost> CreateAsync(params MarkScaleContent[] scales)
        {
            var provider = new ServiceCollection()
                .AddSingleton<IMarkScaleService>(new FakeMarkScaleService(scales))
                .BuildServiceProvider();
            var shell = new MainViewModel();
            shell.AttachServicesForTests(provider);
            shell.MarkScales = scales;
            var viewModel = new MarkScaleSettingsViewModel(shell);
            await viewModel.LoadAsync();
            return new MarkScaleSettingsScreenshotHost(provider, viewModel);
        }

        public ValueTask DisposeAsync()
        {
            _provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
