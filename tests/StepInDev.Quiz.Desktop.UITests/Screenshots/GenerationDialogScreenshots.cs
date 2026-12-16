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
using StepInDev.Quiz.Desktop.Controls;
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
public sealed class GenerationDialogScreenshots
{
    [AvaloniaTest]
    public void CreateVariantDialog_Idle()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Дроби", prompt: "Какое равно половине?"));
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби");
        viewModel.Materials.SetSelections(
        [
            MaterialSelection.BuiltIn("stepindev"),
            MaterialSelection.Folder("/home/teacher/materials")
        ]);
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
    public void CreateVariantDialog_WithImageWarning()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Дроби", prompt: "Какое равно половине?"));
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби", imageQuestionCount: 2, totalQuestionCount: 5);
        var window = new CreateVariantWindow
        {
            Width = 640,
            Height = 400,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "create-variant-dialog-image-warning"));
    }

    [AvaloniaTest]
    public void CreateVariantDialog_AllImagesBlocked()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Дроби", prompt: "Какое равно половине?"));
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби", imageQuestionCount: 3, totalQuestionCount: 3);
        var window = new CreateVariantWindow
        {
            Width = 640,
            Height = 400,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "create-variant-dialog-all-images"));
    }

    [AvaloniaTest]
    public void MaterialsFlyout_Open()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        var window = new GenerateQuizWindow
        {
            Width = 680,
            Height = 640,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var chipsBar = window.GetVisualDescendants().OfType<MaterialChipsBar>().Single();
        var addButton = chipsBar.FindControl<Button>("AddButton")!;
        var bounds = addButton.Bounds;
        var point = addButton.TranslatePoint(new Point(bounds.Width / 2, bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.That(addButton.Flyout!.IsOpen, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "materials-flyout-open"));
    }

    [AvaloniaTest]
    public void GenerateQuizDialog_Idle()
    {
        using var host = new EditorTestHost();
        var viewModel = new GenerateQuizViewModel(host.Shell);
        var rootFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var materialsFolder = Directory.CreateDirectory(Path.Combine(rootFolder, "lesson-materials"));
        try
        {
            File.WriteAllText(Path.Combine(materialsFolder.FullName, "notes.txt"), "notes");
            viewModel.Materials.SetSelections(
            [
                MaterialSelection.BuiltIn("stepindev"),
                MaterialSelection.Folder(materialsFolder.FullName)
            ]);
            var window = new GenerateQuizWindow
            {
                Width = 680,
                Height = 640,
                DataContext = viewModel
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(window.PromptBox));
            Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-quiz-dialog-idle"));
        }
        finally
        {
            Directory.Delete(rootFolder, recursive: true);
        }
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

        viewModel.RequestClose();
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
        var viewModel = new CreateVariantViewModel(host.Shell, host.Seed.Id, "Дроби");
        viewModel.Materials.SetSelections(
        [
            MaterialSelection.BuiltIn("stepindev"),
            MaterialSelection.Folder("/home/teacher/materials")
        ]);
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

        viewModel.RequestClose();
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

        viewModel.RequestClose();
        UiPump.Until(() => !viewModel.IsBusy, TimeSpan.FromSeconds(2));
    }

    [AvaloniaTest]
    public void GenerateQuestionsDialog_Idle()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Дроби", prompt: "Какое равно половине?"));
        var viewModel = new GenerateQuestionsViewModel(host.Shell, host.Seed);
        var rootFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var materialsFolder = Directory.CreateDirectory(Path.Combine(rootFolder, "lesson-materials"));
        try
        {
            File.WriteAllText(Path.Combine(materialsFolder.FullName, "notes.txt"), "notes");
            viewModel.Materials.SetSelections(
            [
                MaterialSelection.BuiltIn("stepindev"),
                MaterialSelection.Folder(materialsFolder.FullName)
            ]);
            var window = new GenerateQuestionsWindow
            {
                Width = 680,
                Height = 660,
                DataContext = viewModel
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(window.PromptBox));
            Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-questions-dialog-idle"));
        }
        finally
        {
            Directory.Delete(rootFolder, recursive: true);
        }
    }

    [AvaloniaTest]
    public void GenerateQuestionsDialog_WithAttemptsWarning()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Дроби", prompt: "Какое равно половине?"));
        var viewModel = new GenerateQuestionsViewModel(host.Shell, host.Seed, existingAttemptCount: 3);
        var window = new GenerateQuestionsWindow
        {
            Width = 680,
            Height = 660,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.ShowAttemptsWarning, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-questions-dialog-attempts"));
    }

    [AvaloniaTest]
    public void GenerateQuestionsDialog_EmptyQuizPromptRequired()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz(title: "Новый тест"));
        var viewModel = new GenerateQuestionsViewModel(host.Shell, host.Seed);
        var window = new GenerateQuestionsWindow
        {
            Width = 680,
            Height = 660,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var addButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Content as string == "Добавить");
        Assert.That(viewModel.GenerateCommand.CanExecute(null), Is.False);
        Assert.That(addButton.IsEffectivelyEnabled, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "generate-questions-dialog-empty"));
    }
}
