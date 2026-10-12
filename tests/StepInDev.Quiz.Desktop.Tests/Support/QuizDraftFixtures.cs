using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal static class QuizDraftFixtures
{
    public static readonly DateTimeOffset CreatedAt = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    public static QuizDraft EmptyQuiz(string title = "Untitled")
    {
        var id = Guid.NewGuid();
        return new QuizDraft(id, title, "AAAA2B", CreatedAt, CreatedAt, []);
    }

    public static QuizDraft SingleChoiceQuiz(
        string title = "Ready quiz",
        string prompt = "Pick one",
        bool markCorrect = true)
    {
        var questionId = Guid.NewGuid();
        var choices = new[]
        {
            new ChoiceDraft(Guid.NewGuid(), "A", markCorrect),
            new ChoiceDraft(Guid.NewGuid(), "B", false)
        };

        return new QuizDraft(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            [new QuestionDraft(questionId, prompt, QuestionType.SingleChoice, string.Empty, choices)]);
    }

    public static QuestionDraft SingleChoiceQuestion(
        string prompt = "Pick one",
        bool firstCorrect = true,
        bool secondCorrect = false)
    {
        return new QuestionDraft(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceDraft(Guid.NewGuid(), "A", firstCorrect),
                new ChoiceDraft(Guid.NewGuid(), "B", secondCorrect)
            ]);
    }

}
