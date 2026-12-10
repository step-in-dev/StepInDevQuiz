using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuizAttemptAnswersPromptPreviewTests
{
    private static readonly string[] ExpectedNumberTexts = ["1.", "2."];

    [AvaloniaTest]
    public void SubmittedAttempt_RendersCompactPromptPreviewsWithCodeAndTables()
    {
        var q1Id = Guid.NewGuid();
        var q2Id = Guid.NewGuid();
        var questions = new[]
        {
            new QuizSnapshotQuestion(
                q1Id,
                "Что выведет `print(x)` для следующего кода?\n```python\nx = 2 + 3\nprint(x)\n```",
                QuestionType.OpenText,
                "5",
                [],
                OpenTextRule: new OpenTextRule(OpenTextMode.ProgramOutput)),
            new QuizSnapshotQuestion(
                q2Id,
                "Выберите верный результат по таблице:\n| A | B |\n| --- | --- |\n| 1 | 2 |",
                QuestionType.SingleChoice,
                string.Empty,
                [new QuizSnapshotChoice(Guid.NewGuid(), "Вариант 1", true, string.Empty)]),
        };
        var submission = new QuizSubmission(
        [
            new SubmittedAnswer(q1Id, null, "5"),
            new SubmittedAnswer(q2Id, [questions[1].Choices[0].Id], null),
        ]);
        var grade = new QuizGrade(
            2,
            2,
            [
                new QuestionGrade(q1Id, true),
                new QuestionGrade(q2Id, true),
            ]);

        var window = ShowAnswersWindow(questions, submission, grade);
        var previews = window.GetVisualDescendants().OfType<PromptPreviewControl>().ToList();
        Assert.That(previews, Has.Count.EqualTo(2));
        Assert.That(previews.All(p => p.Classes.Contains("compact")), Is.True);

        var codeBlocks = previews[0].GetVisualDescendants().OfType<Border>()
            .Where(b => b.Classes.Contains("prompt-preview-code"))
            .ToList();
        Assert.That(codeBlocks, Has.Count.EqualTo(1));

        var tables = previews[1].GetVisualDescendants().OfType<ScrollViewer>()
            .Where(s => s.Classes.Contains("prompt-preview-table"))
            .ToList();
        Assert.That(tables, Has.Count.EqualTo(1));

        var numberTexts = window.GetVisualDescendants().OfType<TextBlock>()
            .Select(tb => tb.Text)
            .Where(t => t is "1." or "2.")
            .ToList();
        Assert.That(numberTexts, Is.EqualTo(ExpectedNumberTexts));

        var allRenderedTexts = previews
            .SelectMany(p => p.GetVisualDescendants().OfType<TextBlock>())
            .Select(GetFullText)
            .ToList();
        Assert.That(allRenderedTexts.Any(t => t.Contains("```", StringComparison.Ordinal)), Is.False);
    }

    [AvaloniaTest]
    public void CodeFirstAndTableFirstPrompts_ParseWithoutNumberPrefixInterference()
    {
        var q1Id = Guid.NewGuid();
        var q2Id = Guid.NewGuid();
        var questions = new[]
        {
            new QuizSnapshotQuestion(
                q1Id,
                "```python\nprint('ok')\n```",
                QuestionType.OpenText,
                "ok",
                []),
            new QuizSnapshotQuestion(
                q2Id,
                "| X | Y |\n| --- | --- |\n| 10 | 20 |",
                QuestionType.OpenText,
                "30",
                []),
        };
        var submission = new QuizSubmission(
        [
            new SubmittedAnswer(q1Id, null, "ok"),
            new SubmittedAnswer(q2Id, null, "30"),
        ]);
        var grade = new QuizGrade(
            2,
            2,
            [
                new QuestionGrade(q1Id, true),
                new QuestionGrade(q2Id, true),
            ]);

        var window = ShowAnswersWindow(questions, submission, grade);
        var previews = window.GetVisualDescendants().OfType<PromptPreviewControl>().ToList();
        Assert.That(previews, Has.Count.EqualTo(2));

        Assert.That(
            previews[0].GetVisualDescendants().OfType<Border>().Any(b => b.Classes.Contains("prompt-preview-code")),
            Is.True);
        Assert.That(
            previews[1].GetVisualDescendants().OfType<ScrollViewer>().Any(s => s.Classes.Contains("prompt-preview-table")),
            Is.True);
    }

    [AvaloniaTest]
    public async Task RefreshCommand_ReloadsUpdatedSnapshot_UpdatesPromptPreviews()
    {
        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
        var q1Id = Guid.NewGuid();
        var detail1 = CreateDetail(
            [new QuizSnapshotQuestion(q1Id, "Первый вариант `a`", QuestionType.OpenText, "1", [])],
            new QuizSubmission([new SubmittedAnswer(q1Id, null, "1")]),
            new QuizGrade(0, 1, [new QuestionGrade(q1Id, false)]));
        var detail2 = CreateDetail(
            [new QuizSnapshotQuestion(q1Id, "Обновлённый код:\n```python\nprint(42)\n```", QuestionType.OpenText, "42", [])],
            new QuizSubmission([new SubmittedAnswer(q1Id, null, "42")]),
            new QuizGrade(1, 1, [new QuestionGrade(q1Id, true)]));

        var currentDetail = detail1;
        var summary = new QuizAttemptSummary(
            detail1.Id,
            "Иванов Иван",
            QuizAttemptStatus.Opened,
            openedAt,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: openedAt.AddSeconds(10),
            CurrentQuestion: 1,
            QuestionCount: 1);

        var viewModel = new QuizAttemptAnswersViewModel(
            summary,
            (_, _) => Task.FromResult(currentDetail));
        await viewModel.LoadSnapshotAsync();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 480,
            DataContext = viewModel,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var initialPreview = window.GetVisualDescendants().OfType<PromptPreviewControl>().Single();
        Assert.That(
            initialPreview.GetVisualDescendants().OfType<Border>().Any(b => b.Classes.Contains("prompt-preview-code")),
            Is.False);

        currentDetail = detail2;
        viewModel.NotifyListRevision(summary with { ProgressUpdatedAt = openedAt.AddSeconds(25), Correct = 1 });
        await viewModel.RefreshCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        var updatedPreview = window.GetVisualDescendants().OfType<PromptPreviewControl>().Single();
        Assert.That(
            updatedPreview.GetVisualDescendants().OfType<Border>().Any(b => b.Classes.Contains("prompt-preview-code")),
            Is.True);
        Assert.That(
            updatedPreview.GetVisualDescendants().OfType<TextBlock>().Select(GetFullText),
            Has.Some.Contains("Обновлённый код:"));
    }

    [AvaloniaTest]
    public void CompactMode_UsesZeroMinHeightTransparentFrameAndSemiBoldParagraphs_WhileEditorDefaultRemainsUnchanged()
    {
        var q1Id = Guid.NewGuid();
        var questions = new[]
        {
            new QuizSnapshotQuestion(
                q1Id,
                "Проверьте значение `count`.",
                QuestionType.OpenText,
                "3",
                []),
        };
        var submission = new QuizSubmission([new SubmittedAnswer(q1Id, null, "3")]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(q1Id, true)]);

        var answersWindow = ShowAnswersWindow(questions, submission, grade);
        var compactPreview = answersWindow.GetVisualDescendants().OfType<PromptPreviewControl>().Single();
        var compactFrame = compactPreview.GetVisualDescendants().OfType<Border>()
            .Single(b => b.Name == "Frame");

        Assert.That(compactFrame.MinHeight, Is.EqualTo(0));
        Assert.That(compactFrame.Padding, Is.EqualTo(default(Thickness)));
        Assert.That((compactFrame.Background as ISolidColorBrush)?.Color, Is.EqualTo(Colors.Transparent));
        Assert.That(((StackPanel)compactPreview.Blocks).Spacing, Is.EqualTo(6));

        var compactParagraph = compactPreview.GetVisualDescendants().OfType<TextBlock>()
            .Single(tb => tb.Classes.Contains("prompt-preview-paragraph"));
        Assert.That(compactParagraph.FontWeight, Is.EqualTo(FontWeight.SemiBold));

        var inlineCodeRun = compactParagraph.Inlines!.OfType<Run>()
            .Single(r => r.Text is not null && r.Text.Contains("count", StringComparison.Ordinal));
        Assert.That(inlineCodeRun.FontWeight, Is.EqualTo(FontWeight.Normal));

        var editorPreview = new PromptPreviewControl();
        editorPreview.Update("Проверьте значение `count`.");
        var editorWindow = new Window
        {
            Width = 400,
            Height = 200,
            Content = editorPreview,
        };
        editorWindow.Show();
        Dispatcher.UIThread.RunJobs();

        var editorFrame = editorPreview.GetVisualDescendants().OfType<Border>()
            .Single(b => b.Name == "Frame");
        Assert.That(editorFrame.MinHeight, Is.EqualTo(56));
        Assert.That(editorFrame.Padding, Is.EqualTo(new Thickness(10, 8)));
        Assert.That((editorFrame.Background as ISolidColorBrush)?.Color, Is.EqualTo(Colors.White));
        Assert.That(((StackPanel)editorPreview.Blocks).Spacing, Is.EqualTo(10));

        var editorParagraph = editorPreview.GetVisualDescendants().OfType<TextBlock>()
            .Single(tb => tb.Classes.Contains("prompt-preview-paragraph"));
        Assert.That(editorParagraph.FontWeight, Is.EqualTo(FontWeight.Normal));
    }

    [AvaloniaTest]
    public void PromptProperty_AttachedWithNull_RendersEmptyPlaceholder_AndUpdatesInPlace()
    {
        var preview = new PromptPreviewControl();
        var window = new Window
        {
            Width = 400,
            Height = 200,
            Content = preview,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var emptyText = preview.GetVisualDescendants().OfType<TextBlock>().Select(GetFullText).Single();
        Assert.That(emptyText, Is.EqualTo(PromptPreviewControl.EmptyPromptText));

        preview.Prompt = "Первый текст";
        Dispatcher.UIThread.RunJobs();
        Assert.That(
            preview.GetVisualDescendants().OfType<TextBlock>().Select(GetFullText).Single(),
            Is.EqualTo("Первый текст"));

        preview.Update("```python\nprint(1)\n```");
        Dispatcher.UIThread.RunJobs();
        Assert.That(
            preview.GetVisualDescendants().OfType<Border>().Any(b => b.Classes.Contains("prompt-preview-code")),
            Is.True);

        preview.Prompt = "Первый текст";
        Dispatcher.UIThread.RunJobs();
        Assert.That(
            preview.GetVisualDescendants().OfType<TextBlock>().Select(GetFullText).Single(),
            Is.EqualTo("Первый текст"));
    }

    private static QuizAttemptAnswersWindow ShowAnswersWindow(
        IReadOnlyList<QuizSnapshotQuestion> questions,
        QuizSubmission submission,
        QuizGrade grade)
    {
        var openedAt = new DateTimeOffset(2026, 11, 1, 9, 16, 27, TimeSpan.Zero);
        var detail = CreateDetail(questions, submission, grade);
        var summary = new QuizAttemptSummary(
            detail.Id,
            "Петров Пётр",
            QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(1),
            Correct: grade.Correct,
            Total: grade.Total,
            ProgressUpdatedAt: openedAt.AddMinutes(1));
        var viewModel = new QuizAttemptAnswersViewModel(
            summary,
            (_, _) => Task.FromResult(detail));
        viewModel.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = new QuizAttemptAnswersWindow
        {
            Width = 720,
            Height = 640,
            DataContext = viewModel,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static QuizAttemptDetail CreateDetail(
        IReadOnlyList<QuizSnapshotQuestion> questions,
        QuizSubmission submission,
        QuizGrade grade)
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Тест",
            "AAAA1B",
            questions);
        return new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));
    }

    private static string GetFullText(TextBlock textBlock)
    {
        if (textBlock.Inlines is { Count: > 0 })
        {
            return string.Concat(textBlock.Inlines.OfType<Run>().Select(r => r.Text));
        }

        return textBlock.Text ?? string.Empty;
    }
}
