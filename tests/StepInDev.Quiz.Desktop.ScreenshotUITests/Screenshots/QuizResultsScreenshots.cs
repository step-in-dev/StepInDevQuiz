using Avalonia;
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
public sealed class QuizResultsScreenshots
{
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
            ClientIpAddress: "192.168.1.10", ClientHostName: "pc-05.school.local")));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Петрова Анна Сергеевна",
            QuizAttemptStatus.Opened,
            openedAt.AddMinutes(10),
            SubmittedAt: null,
            Correct: 0,
            Total: 12,
            FocusLossCount: 2,
            ClientIpAddress: "192.168.1.20",
            CurrentQuestion: 1,
            QuestionCount: 12, ClientHostName: "CAB12-03")));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Сидоров Пётр",
            QuizAttemptStatus.Opened,
            openedAt.AddMinutes(15),
            SubmittedAt: null,
            Correct: 3,
            Total: 12,
            FocusLossCount: 1,
            ClientIpAddress: "192.168.1.30",
            CurrentQuestion: 7,
            QuestionCount: 12, ClientHostName: "DESKTOP-LONGHOST123.school.local")));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Козлова Мария",
            QuizAttemptStatus.Opened,
            openedAt.AddMinutes(18),
            SubmittedAt: null,
            Correct: 11,
            Total: 12,
            FocusLossCount: 0,
            ClientIpAddress: "192.168.1.40",
            CurrentQuestion: 12,
            QuestionCount: 12)));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Legacy без прогресса",
            QuizAttemptStatus.Opened,
            openedAt.AddMinutes(19),
            SubmittedAt: null,
            Correct: null,
            Total: null,
            FocusLossCount: null,
            ClientIpAddress: "192.168.1.50")));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Новиков Алексей",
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
            Height = 520,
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
        var partialId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var missingId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var distractorId = Guid.NewGuid();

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
                    partialId,
                    "Отметьте гласные.",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(firstCorrectId, "A", true, ""),
                        new QuizSnapshotChoice(secondCorrectId, "E", true, ""),
                        new QuizSnapshotChoice(distractorId, "B", false, "")
                    ],
                    Points: 2),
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
                new SubmittedAnswer(partialId, [firstCorrectId, secondCorrectId, distractorId], null),
                new SubmittedAnswer(wrongId, null, "Мюнхен")
            ]);
        var grade = new QuizGrade(
            2,
            5,
            [
                new QuestionGrade(correctId, true, 1, 1),
                new QuestionGrade(partialId, false, 1, 2),
                new QuestionGrade(wrongId, false, 0, 1),
                new QuestionGrade(missingId, false, 0, 1)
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
            Correct: 2,
            Total: 5,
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

        Assert.That(viewModel.Items, Has.Count.EqualTo(4));
        Assert.That(viewModel.Items[0].Verdict, Is.EqualTo("верно"));
        Assert.That(viewModel.Items[1].Verdict, Is.EqualTo("частично (1 из 2)"));
        Assert.That(viewModel.Items[1].IsPartial, Is.True);
        Assert.That(viewModel.Items[2].Verdict, Is.EqualTo("неверно"));
        Assert.That(viewModel.Items[3].Verdict, Is.EqualTo(string.Empty));
        Assert.That(viewModel.StatusText, Is.EqualTo("В процессе"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-verdicts"));
    }

    [AvaloniaTest]
    public void Results_AnswersWindowOpenTextOverrideAndPromote()
    {
        using var host = new EditorTestHost();
        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 16, 27, TimeSpan.Zero);
        var questionId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Столицы",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Столица Франции?",
                    QuestionType.OpenText,
                    "Париж",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false, 0, 1)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            System.Text.Json.JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            System.Text.Json.JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            System.Text.Json.JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            detail.Id,
            "Иванов Иван",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(4),
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: openedAt.AddMinutes(4)));
        var viewModel = new QuizAttemptAnswersViewModel(
            row,
            (_, _) => Task.FromResult(detail),
            new AttemptAnswerActions(
                snapshot.Id,
                (_, _, _, _) => Task.FromResult(new QuizAttemptRegradeResult(0, 1, 2)),
                (_, _, _, _) => Task.FromResult(new AcceptOpenTextKeyResult(false, null, 0)),
                null,
                null));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();
        viewModel.Items[0].ApplyPromoteState(2);

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 480,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.Items[0].ShowExpected, Is.True);
        Assert.That(viewModel.Items[0].ShowPromoteBanner, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-open-text-promote"));
    }

    [AvaloniaTest]
    public void Results_AttemptRowContextMenu()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;

        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 16, 27, TimeSpan.Zero);
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Иванов Иван",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(4),
            Correct: 8,
            Total: 10,
            FocusLossCount: 1,
            ClientIpAddress: "192.168.1.14",
            ProgressUpdatedAt: openedAt.AddMinutes(4))));
        panel.Attempts.Add(new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Петрова Мария",
            QuizAttemptStatus.Opened,
            openedAt.AddMinutes(1),
            SubmittedAt: null,
            Correct: 3,
            Total: 10,
            FocusLossCount: 0,
            ClientIpAddress: "192.168.1.22",
            ProgressUpdatedAt: openedAt.AddMinutes(3),
            CurrentQuestion: 5,
            QuestionCount: 10))
        {
            IsAlternateRow = true
        });

        var window = new Window
        {
            Width = 1040,
            Height = 320,
            Content = new QuizAttemptsPanelView { DataContext = panel }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var firstRow = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("attempt-item"));
        var nameCell = firstRow.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("attempt-row"));
        var point = nameCell.TranslatePoint(new Point(nameCell.Bounds.Width / 2, nameCell.Bounds.Height / 2), window)
            ?? throw new AssertionException("Could not translate name cell point");
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.That(firstRow.ContextMenu!.IsOpen, Is.True);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-attempt-row-context-menu"));
    }
}
