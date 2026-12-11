using System.Text.Json;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using SkiaSharp;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

[TestFixture]
public sealed class AttemptAnswersScreenshots
{
    [AvaloniaTest]
    public void Results_AnswersWindow_RichPromptPreview()
    {
        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 16, 27, TimeSpan.Zero);
        var q1Id = Guid.NewGuid();
        var q2Id = Guid.NewGuid();
        var q3Id = Guid.NewGuid();
        var rightChoiceId = Guid.NewGuid();
        var wrongChoiceId = Guid.NewGuid();

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Алгоритмы и таблицы",
            "AAAA3B",
            [
                new QuizSnapshotQuestion(
                    q1Id,
                    "Что выведет функция `solve` при вызове `solve(3)`?\n```python\ndef solve(n):\n    # удваиваем и прибавляем 1\n    return n * 2 + 1\n\nprint(solve(3))\n```",
                    QuestionType.OpenText,
                    "7",
                    [],
                    OpenTextRule: new OpenTextRule(OpenTextMode.ProgramOutput)),
                new QuizSnapshotQuestion(
                    q2Id,
                    "| Операция | Сложность |\n| --- | ---: |\n| Поиск в массиве | O(n) |\n| Поиск в словаре | O(1) |\n\nКакая сложность у поиска в словаре?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(wrongChoiceId, "O(n)", false, string.Empty),
                        new QuizSnapshotChoice(rightChoiceId, "O(1)", true, string.Empty),
                    ]),
                new QuizSnapshotQuestion(
                    q3Id,
                    "Как называется структура данных «последний пришёл — первый вышел»?",
                    QuestionType.OpenText,
                    "Стек",
                    []),
            ]);
        var submission = new QuizSubmission(
        [
            new SubmittedAnswer(q1Id, null, "7"),
            new SubmittedAnswer(q2Id, [wrongChoiceId], null),
            new SubmittedAnswer(q3Id, null, "Очередь"),
        ]);
        var grade = new QuizGrade(
            1,
            3,
            [
                new QuestionGrade(q1Id, true),
                new QuestionGrade(q2Id, false),
                new QuestionGrade(q3Id, false),
            ]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            detail.Id,
            "Смирнова Анна",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(4),
            Correct: 1,
            Total: 3,
            ProgressUpdatedAt: openedAt.AddMinutes(4)));
        var viewModel = new QuizAttemptAnswersViewModel(
            row,
            (_, _) => Task.FromResult(detail));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 700,
            DataContext = viewModel,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(viewModel.Items, Has.Count.EqualTo(3));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-rich-prompt-preview"));
    }

    [AvaloniaTest]
    public void Results_AnswersWindow_ScrollableWithActions()
    {
        var window = AttemptAnswersWindowHelpers.ShowScrollableWithActions();
        try
        {
            var viewModel = (QuizAttemptAnswersViewModel)window.DataContext!;
            Assert.That(viewModel.Items, Has.Count.EqualTo(4));
            Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-scrollable-actions"));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void Results_AnswersWindow_WithQuestionImages()
    {
        var openedAt = new DateTimeOffset(2026, 11, 21, 10, 15, 0, TimeSpan.Zero);
        var q1Id = Guid.NewGuid();
        var q2Id = Guid.NewGuid();
        var q3Id = Guid.NewGuid();
        var choiceRight = Guid.NewGuid();
        var choiceWrong = Guid.NewGuid();

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Графы и схемы",
            "AAAA5B",
            [
                new QuizSnapshotQuestion(
                    q1Id,
                    "Что выведет обход графа на схеме?\n```python\nprint(bfs(start=1))\n```",
                    QuestionType.OpenText,
                    "1 2 3",
                    [],
                    OpenTextRule: new OpenTextRule(OpenTextMode.ProgramOutput)),
                new QuizSnapshotQuestion(
                    q2Id,
                    "Какой узел является корнем дерева?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(choiceRight, "Узел A", true, string.Empty),
                        new QuizSnapshotChoice(choiceWrong, "Узел B", false, string.Empty),
                    ]),
                new QuizSnapshotQuestion(
                    q3Id,
                    "Сколько рёбер в полном графе из 4 вершин?",
                    QuestionType.OpenText,
                    "6",
                    []),
            ]);
        var submission = new QuizSubmission(
        [
            new SubmittedAnswer(q1Id, null, "1 2 3"),
            new SubmittedAnswer(q2Id, [choiceWrong], null),
            new SubmittedAnswer(q3Id, null, "6"),
        ]);
        var grade = new QuizGrade(
            2,
            3,
            [
                new QuestionGrade(q1Id, true),
                new QuestionGrade(q2Id, false),
                new QuestionGrade(q3Id, true),
            ]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            new Dictionary<Guid, string>
            {
                [q1Id] = "img-code",
                [q2Id] = "img-tree",
            });

        var images = new Dictionary<string, byte[]>
        {
            ["img-code"] = CreatePngBytes(280, 120, new SKColor(45, 110, 185)),
            ["img-tree"] = CreatePngBytes(180, 110, new SKColor(55, 145, 95)),
        };

        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            detail.Id,
            "Петрова Елена",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(6),
            Correct: 2,
            Total: 3,
            ProgressUpdatedAt: openedAt.AddMinutes(6)));

        using var viewModel = new QuizAttemptAnswersViewModel(
            row,
            (_, _) => Task.FromResult(detail),
            loadImage: (id, _) => Task.FromResult<QuizImageData?>(
                images.TryGetValue(id, out var bytes)
                    ? new QuizImageData(id, "image/png", 200, 120, bytes)
                    : null));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 760,
            DataContext = viewModel,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            Assert.That(viewModel.Items, Has.Count.EqualTo(3));
            Assert.That(viewModel.Items[0].HasImagePreview, Is.True);
            Assert.That(viewModel.Items[1].HasImagePreview, Is.True);
            Assert.That(viewModel.Items[2].HasImagePreview, Is.False);
            Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-answers-question-images"));
        }
        finally
        {
            window.Close();
        }
    }

    private static byte[] CreatePngBytes(int width, int height, SKColor color)
    {
        using var skBitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(skBitmap))
        {
            canvas.Clear(color);
        }

        using var image = SKImage.FromBitmap(skBitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        return data.ToArray();
    }
}
