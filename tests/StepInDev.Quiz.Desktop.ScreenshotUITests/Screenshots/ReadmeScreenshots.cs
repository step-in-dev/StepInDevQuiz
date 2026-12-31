using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Captures showcase screenshots for the repository README.
/// Run with <c>STEPINDEV_SCREENSHOT_DIR=docs/screenshots</c> and <c>--filter ReadmeScreenshots</c>.
/// </summary>
[TestFixture]
public sealed class ReadmeScreenshots
{
    private const double ShowcaseWidth = 1220;
    private const double ShowcaseHeight = 740;

    [AvaloniaTest]
    public async Task Readme_DesktopQuizEditor()
    {
        var markScale = FakeMarkScaleService.Starter();
        var now = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
        var pythonQuiz = CreatePythonQuiz(now, markScale.Id);

        using var host = new EditorTestHost(pythonQuiz);
        ConfigureRunningServer(host);

        var grade7 = new QuizFolderSummary(Guid.NewGuid(), "7 класс", now);
        var grade8 = new QuizFolderSummary(Guid.NewGuid(), "8 класс", now);
        host.Folders.Seed(grade7);
        host.Folders.Seed(grade8);
        host.QuizService.Seed(pythonQuiz, grade8.Id);
        host.QuizService.Seed(
            QuizContentFixtures.SingleChoiceQuiz(title: "Циклы for и while — вариант 2") with { Mode = QuizMode.Control },
            grade8.Id);
        host.QuizService.Seed(
            QuizContentFixtures.SingleChoiceQuiz(title: "Системы счисления") with { Mode = QuizMode.Practice },
            grade8.Id);
        host.QuizService.Seed(
            QuizContentFixtures.SingleChoiceQuiz(title: "Алгоритмы и исполнители") with { Mode = QuizMode.Control },
            grade7.Id);

        await host.Shell.QuizWorkspace.LoadAsync();
        await host.Shell.QuizWorkspace.SelectQuizAsync(pythonQuiz.Id);

        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, ShowcaseWidth, ShowcaseHeight);
        window.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.QuizWorkspace.SelectedEditor, Is.Not.Null);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "desktop-quiz-editor"));
    }

    [AvaloniaTest]
    public async Task Readme_DesktopCrossword()
    {
        var now = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
        using var host = new EditorTestHost();
        ConfigureRunningServer(host);

        var grade6 = new CrosswordFolderSummary(Guid.NewGuid(), "Информатика 6 класс", now);
        var grade7 = new CrosswordFolderSummary(Guid.NewGuid(), "Информатика 7 класс", now);
        var grade8 = new CrosswordFolderSummary(Guid.NewGuid(), "Информатика 8 класс", now);
        host.CrosswordFolders.Seed(grade6);
        host.CrosswordFolders.Seed(grade7);
        host.CrosswordFolders.Seed(grade8);

        var featuredLayout = CrosswordGenerator.Generate(
            [
                new CrosswordEntry("АЛГОРИТМ", "Понятное и точное предписание исполнителю"),
                new CrosswordEntry("ИНФОРМАЦИЯ", "Сведения об окружающем мире"),
                new CrosswordEntry("КОМПЬЮТЕР", "Устройство для обработки информации"),
                new CrosswordEntry("МОНИТОР", "Устройство вывода изображения"),
                new CrosswordEntry("КЛАВИАТУРА", "Устройство ввода текста"),
                new CrosswordEntry("ПРОГРАММА", "Последовательность команд для компьютера"),
                new CrosswordEntry("ФАЙЛ", "Поименованная область данных на диске"),
                new CrosswordEntry("ПАПКА", "Контейнер для хранения файлов"),
                new CrosswordEntry("ПИКСЕЛЬ", "Наименьший элемент изображения"),
                new CrosswordEntry("МЫШЬ", "Манипулятор для управления курсором"),
            ],
            new Random(42)).Layout;
        var simpleLayout = CrosswordGenerator.Generate(
            [
                new CrosswordEntry("БИТ", "Минимальная единица информации"),
                new CrosswordEntry("БАЙТ", "Восемь бит"),
            ],
            new Random(1)).Layout;

        var featured = new CrosswordDetails(
            Guid.NewGuid(),
            "Компьютер и информация",
            "CW6K4A",
            grade6.Id,
            featuredLayout,
            now,
            now);
        host.CrosswordService.Seed(featured);
        host.CrosswordService.Seed(new CrosswordDetails(
            Guid.NewGuid(), "Файлы и папки", "CW6F2B", grade6.Id, simpleLayout, now, now));
        host.CrosswordService.Seed(new CrosswordDetails(
            Guid.NewGuid(), "Кодирование текста", "CW7C3D", grade7.Id, simpleLayout, now, now));
        host.CrosswordService.Seed(new CrosswordDetails(
            Guid.NewGuid(), "Алгоритмы, условия и циклы", "CW8A9E", grade8.Id, simpleLayout, now, now));

        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        var featuredNode = workspace.TreeRoots
            .OfType<LibraryFolderNodeViewModel>()
            .SelectMany(folder => folder.Items.OfType<CrosswordNodeViewModel>())
            .Single(node => node.Id == featured.Id);
        await workspace.SelectNodeAsync(featuredNode);

        host.Shell.SelectedSection = WorkspaceSection.Crosswords;
        host.Shell.CurrentPage = workspace;

        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, ShowcaseWidth, ShowcaseHeight);
        window.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.SelectedDetails, Is.Not.Null);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "desktop-crossword"));
    }

    [AvaloniaTest]
    public async Task Readme_DesktopTypingResults()
    {
        using var host = new EditorTestHost();
        ConfigureRunningServer(host);

        var now = DateTimeOffset.UtcNow;
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Контроль скорости",
            TypingLanguage.Ru,
            "Кот сидит на тёплом окне и смотрит на осенний сад.",
            "CTRL01",
            null,
            now,
            now,
            TypingMode.Control,
            AllowHints: false);
        host.TypingTexts.Seed(details);

        var run1Id = Guid.NewGuid();
        var run2Id = Guid.NewGuid();
        host.TypingRuns.Runs.Add(new TypingRunSummary(run1Id, details.Id, "8А", now.AddMinutes(-15), IsActive: true, 0, null));
        host.TypingRuns.Runs.Add(new TypingRunSummary(run2Id, details.Id, "8Б", now.AddDays(-1), IsActive: false, 0, null));
        host.TypingAttempts.Items.AddRange(
        [
            new TypingAttemptSummary(
                Guid.NewGuid(), "Иванова Мария", QuizAttemptStatus.Submitted,
                now.AddMinutes(-8), now.AddMinutes(-7), now.AddMinutes(-7),
                50, 50, 15_000, 1, 200, 98.0, "ё", "10.0.0.11", "lab-01.school", run1Id),
            new TypingAttemptSummary(
                Guid.NewGuid(), "Петров Алексей", QuizAttemptStatus.Opened,
                now.AddMinutes(-2), null, now.AddSeconds(-5),
                32, 50, null, null, null, null, null, "10.0.0.12", "lab-02.school", run1Id),
            new TypingAttemptSummary(
                Guid.NewGuid(), "Козлов Дмитрий", QuizAttemptStatus.Submitted,
                now.AddMinutes(-6), now.AddMinutes(-5), now.AddMinutes(-5),
                50, 50, 17_500, 2, 171, 96.2, "т о", "10.0.0.13", "lab-03.school", run1Id),
            new TypingAttemptSummary(
                Guid.NewGuid(), "Сидорова Анна", QuizAttemptStatus.Submitted,
                now.AddDays(-1), now.AddDays(-1).AddMinutes(1), now.AddDays(-1).AddMinutes(1),
                50, 50, 20_000, 3, 150, 94.3, "т ,", "10.0.0.14", null, run2Id),
        ]);

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;

        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, ShowcaseWidth, ShowcaseHeight);
        window.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        editor.SelectResultsTabCommand.Execute(null);
        for (var i = 0; i < 40 && !host.Shell.TypingWorkspace.AttemptsPanel.HasAttempts; i++)
        {
            await Task.Delay(25);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.That(host.Shell.TypingWorkspace.AttemptsPanel.HasAttempts, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "desktop-typing-results"));
    }

    private static void ConfigureRunningServer(EditorTestHost host)
    {
        host.Shell.Urls.Clear();
        host.Shell.Urls.Add("http://192.168.1.42:38471");
        host.Shell.SelectedUrl = "http://192.168.1.42:38471";
        host.Shell.IsServerRunning = true;
    }

    private static QuizContent CreatePythonQuiz(DateTimeOffset now, Guid markScaleId)
    {
        var q1 = new QuestionContent(
            Guid.NewGuid(),
            "Что выведет эта программа?\n```python\ntotal = 0\nfor i in range(1, 5):\n    total += i\nprint(total)\n```",
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), "10", true),
                new ChoiceContent(Guid.NewGuid(), "15", false),
                new ChoiceContent(Guid.NewGuid(), "6", false),
                new ChoiceContent(Guid.NewGuid(), "4", false),
            ],
            Points: 2);

        var q2 = new QuestionContent(
            Guid.NewGuid(),
            "Выберите все верные утверждения о цикле `while`.",
            QuestionType.MultipleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), "Условие проверяется перед каждой итерацией", true),
                new ChoiceContent(Guid.NewGuid(), "Тело цикла может не выполниться ни разу", true),
                new ChoiceContent(Guid.NewGuid(), "Всегда выполняется ровно 10 раз", false),
            ],
            Points: 2);

        return new QuizContent(
            Guid.NewGuid(),
            "Циклы for и while",
            "PY8A4K",
            now,
            now,
            [q1, q2],
            Mode: QuizMode.Control,
            TimeLimitMinutes: 15,
            MarkScaleId: markScaleId,
            QuestionShuffle: QuestionShuffle.ByPoints);
    }
}
