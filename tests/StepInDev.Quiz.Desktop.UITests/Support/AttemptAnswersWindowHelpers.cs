using System.Text.Json;
using Avalonia.Threading;
using SkiaSharp;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class AttemptAnswersWindowHelpers
{
    public static QuizAttemptAnswersWindow ShowScrollableWithActions(int height = 520)
    {
        var openedAt = new DateTimeOffset(2026, 11, 21, 18, 24, 22, TimeSpan.Zero);
        var q1Id = Guid.NewGuid();
        var q2Id = Guid.NewGuid();
        var q3Id = Guid.NewGuid();
        var q4Id = Guid.NewGuid();

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Циклы и операторы",
            "AAAA4B",
            [
                new QuizSnapshotQuestion(
                    q1Id,
                    "Впиши пропущенный оператор, чтобы `print(7 __ 3)` вывело `2`. Запиши только оператор.",
                    QuestionType.OpenText,
                    "//",
                    [],
                    Points: 2),
                new QuizSnapshotQuestion(
                    q2Id,
                    "Чем отличается вывод второй программы от первой?\nПервая:\n```\nprint(list(range(3)))\n```\nВторая:\n```\nprint(list(range(4)))\n```",
                    QuestionType.OpenText,
                    "Во второй на один элемент больше",
                    []),
                new QuizSnapshotQuestion(
                    q3Id,
                    "Что выведет цикл?\n```python\nfor i in range(5):\n    print(i)\n```",
                    QuestionType.OpenText,
                    "0 1 2 3 4",
                    []),
                new QuizSnapshotQuestion(
                    q4Id,
                    "Напишите заголовок цикла, который повторяет действие ровно 7 раз.",
                    QuestionType.OpenText,
                    "for i in range(7):",
                    []),
            ]);
        var submission = new QuizSubmission(
        [
            new SubmittedAnswer(q1Id, null, string.Empty),
            new SubmittedAnswer(q2Id, null, string.Empty),
            new SubmittedAnswer(q3Id, null, "0 1 2 3 4"),
            new SubmittedAnswer(q4Id, null, "for i in range(7):"),
        ]);
        var grade = new QuizGrade(
            2,
            5,
            [
                new QuestionGrade(q1Id, false, 0, 2),
                new QuestionGrade(q2Id, false, 0, 1),
                new QuestionGrade(q3Id, true, 1, 1),
                new QuestionGrade(q4Id, true, 1, 1),
            ]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));
        var summary = new QuizAttemptSummary(
            detail.Id,
            "ddd",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(3),
            Correct: 2,
            Total: 5,
            ProgressUpdatedAt: openedAt.AddMinutes(3));
        var viewModel = new QuizAttemptAnswersViewModel(
            summary,
            (_, _) => Task.FromResult(detail),
            new AttemptAnswerActions(
                snapshot.Id,
                (_, _, _, _) => Task.FromResult(new QuizAttemptRegradeResult(2, 5, 0)),
                (_, _, _, _) => Task.FromResult(new AcceptOpenTextKeyResult(false, null, 0)),
                null,
                null));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = height,
            DataContext = viewModel,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    public static byte[] CreatePngBytes(int width, int height, SKColor color)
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
