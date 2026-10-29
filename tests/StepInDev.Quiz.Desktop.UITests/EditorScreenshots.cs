using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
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
            Width = 520,
            Height = 360,
            DataContext = viewModel
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "create-variant-dialog"));
    }

    [AvaloniaTest]
    public void Editor_QuestionRemovalMidFade()
    {
        using var host = new EditorTestHost(TwoQuestionsQuiz());
        var (window, questionsList) = ShowEditorWithList(host);

        FindQuestionDeleteButton(questionsList, index: 0)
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
        using var host = new EditorTestHost(TwoQuestionsQuiz());
        var (window, questionsList) = ShowEditorWithList(host);
        var removedId = host.Editor.Questions[0].Id;

        FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();

        var restored = host.Editor.Questions.Single(q => q.Id == removedId);
        Assert.That(restored.IsJustMoved, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-question-restored-flash"));
    }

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

    private static Button FindQuestionDeleteButton(ItemsControl questionsList, int index)
    {
        var container = questionsList.ContainerFromIndex(index);
        Assert.That(container, Is.Not.Null);

        var card = container!.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));
        Assert.That(card, Is.Not.Null);

        var deleteButton = card!.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(button => Equals(ToolTip.GetTip(button), "Удалить"));
        Assert.That(deleteButton, Is.Not.Null);
        return deleteButton!;
    }

    private static QuizContent TwoQuestionsQuiz()
    {
        return new QuizContent(
            Guid.NewGuid(),
            "Удаление вопроса",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Первый вопрос — его удалят",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", true),
                        new ChoiceContent(Guid.NewGuid(), "B", false),
                    ]),
                new QuestionContent(
                    Guid.NewGuid(),
                    "Второй вопрос останется на месте",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", true),
                        new ChoiceContent(Guid.NewGuid(), "B", false),
                    ]),
            ]);
    }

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
}
