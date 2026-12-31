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
public sealed class QuizEditorScreenshots
{
    [AvaloniaTest]
    public void Editor_ReadySingleChoiceQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Готовый тест", prompt: "Выберите «правильный» ответ — один"));
        var window = ScreenshotHosts.ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-single-choice"));
    }

    [AvaloniaTest]
    public void Editor_ReadyMultipleChoiceQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.MultipleChoiceQuiz(
                title: "Несколько вариантов",
                prompt: "Выберите все верные утверждения"));
        var window = ScreenshotHosts.ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-multiple-choice"));
    }

    [AvaloniaTest]
    public void Editor_ReadyOrderQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.OrderQuiz(
                title: "По порядку",
                prompt: "Расставьте шаги алгоритма"));
        var window = ScreenshotHosts.ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-order"));
    }

    [AvaloniaTest]
    public void Editor_ReadyMatchingQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.MatchingQuiz(
                title: "Соответствие",
                prompt: "Соотнесите термин и определение"));
        var window = ScreenshotHosts.ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-matching"));
    }

    [AvaloniaTest]
    public void Editor_ReadyOpenTextQuiz()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.OpenTextQuiz(
                title: "Открытый вопрос",
                prompt: "Столица Франции?"));
        var window = ScreenshotHosts.ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-ready-open-text"));
    }

    [AvaloniaTest]
    public void Editor_OpenTextNumericWithVariants()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.OpenTextQuiz(
                title: "Число с вариантами",
                prompt: "Чему равно π с точностью до сотых?",
                acceptedAnswer: "3,14",
                openTextRule: new OpenTextRule(
                    OpenTextMode.Numeric,
                    NumericTolerance: 0.01m,
                    AdditionalAcceptedAnswers: ["3.14", "3,141"])));
        var window = ScreenshotHosts.ShowEditor(host);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-open-text-numeric-variants"));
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
        var window = ScreenshotHosts.ShowEditor(host);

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

        var badge = TakingSettingsHelpers.RequireBadge<Button>(editor, "MarkScaleBadge");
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

        var badge = TakingSettingsHelpers.RequireBadge<Button>(editor, "MarkScaleBadge");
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
        var window = ScreenshotHosts.ShowEditor(host);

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

        var modeBadge = TakingSettingsHelpers.RequireBadge<Button>(editor, "ModeBadge");
        var tip = ToolTip.GetTip(modeBadge) as StackPanel
            ?? throw new AssertionException("ModeBadge tip should be a StackPanel");
        var tipText = string.Join(
            "\n\n",
            tip.Children.OfType<TextBlock>().Select(ScreenshotHosts.InlineText));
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

        var shuffleBadge = TakingSettingsHelpers.RequireBadge<Button>(editor, "QuestionShuffleBadge");
        Assert.That(shuffleBadge.IsVisible, Is.True);

        var flyout = shuffleBadge.Flyout as MenuFlyout
            ?? throw new AssertionException("QuestionShuffleBadge flyout should be a MenuFlyout");
        var menuHeaders = flyout.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToArray();
        Assert.That(menuHeaders, Is.EqualTo(ScreenshotHosts.ExpectedQuestionShuffleMenuHeaders));
        Assert.That(host.Editor.QuestionShuffleText, Is.EqualTo("Все"));

        var tip = ToolTip.GetTip(shuffleBadge) as StackPanel
            ?? throw new AssertionException("QuestionShuffleBadge tip should be a StackPanel");
        var tipText = string.Join(
            "\n\n",
            tip.Children.OfType<TextBlock>().Select(ScreenshotHosts.InlineText));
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

        var timeBadge = TakingSettingsHelpers.RequireBadge<Button>(editor, "TimeLimitBadge");
        timeBadge.Flyout?.ShowAt(timeBadge);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.TimeLimitText, Is.EqualTo("20 мин"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-taking-mode-chips-time-flyout"));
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

        var window = ScreenshotHosts.ShowEditor(host);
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
    public void Editor_ChoiceDragDropIndicator()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Порядок вариантов", prompt: "Перетащите вариант"));
        host.Editor.Questions[0].AddChoiceCommand.Execute(null);
        host.Editor.Questions[0].Choices[2].Text = "C";
        var (window, questionsList) = ScreenshotHosts.ShowEditorWithList(host);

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
        var window = ScreenshotHosts.ShowEditor(host);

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

        var window = ScreenshotHosts.ShowEditor(host);

        Assert.That(question.Choices, Has.Count.EqualTo(QuizLimits.MaxChoicesPerQuestion));
        Assert.That(question.AddChoiceCommand.CanExecute(null), Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-add-choice-disabled"));
    }

    [AvaloniaTest]
    public void Editor_QuestionWithReadinessIssues()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Черновик", prompt: string.Empty, markCorrect: false));
        var window = ScreenshotHosts.ShowEditor(host);

        Assert.That(host.Editor.Questions[0].HasReadinessIssues, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-readiness-issues"));
    }

    [AvaloniaTest]
    public void Editor_QuestionWithImage()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "С изображением", prompt: "Что изображено на рисунке?"));
        var window = ScreenshotHosts.ShowEditor(host);
        var question = host.Editor.Questions[0];

        // Small bitmap: StretchDirection=DownOnly must not upscale it to MaxHeight.
        using var preview = ScreenshotHosts.CreateSolidPreviewBitmap(96, 64);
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
        var window = ScreenshotHosts.ShowEditor(host);
        var question = host.Editor.Questions[0];

        using var preview = ScreenshotHosts.CreateSolidPreviewBitmap(320, 400);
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
        var window = ScreenshotHosts.ShowEditor(host);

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
    public void Editor_QuestionRemovalMidFade()
    {
        using var _ = QuestionRemovalAnimator.OverrideDurationsForTests(
            fadeOut: TimeSpan.FromMilliseconds(42),
            collapse: TimeSpan.FromMilliseconds(24));
        using var host = new EditorTestHost(ScreenshotHosts.RemovalScreenshotQuiz());
        var (window, questionsList) = ScreenshotHosts.ShowEditorWithList(host);

        QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        UiPump.For(TimeSpan.FromMilliseconds(18));

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2), "Still animating — not removed yet");
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-question-removal-mid-fade"));

        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));
    }

    [AvaloniaTest]
    public void Editor_QuestionRestoredAfterUndo()
    {
        using var _ = QuestionRemovalAnimator.OverrideDurationsForTests(
            fadeOut: TimeSpan.FromMilliseconds(24),
            collapse: TimeSpan.FromMilliseconds(24));
        using var host = new EditorTestHost(ScreenshotHosts.RemovalScreenshotQuiz());
        var (window, questionsList) = ScreenshotHosts.ShowEditorWithList(host);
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
}
