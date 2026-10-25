using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal static class QuizContentFixtures
{
    public static readonly DateTimeOffset CreatedAt = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    public static QuizContent EmptyQuiz(string title = "Untitled")
    {
        var id = Guid.NewGuid();
        return new QuizContent(id, title, "AAAA2B", CreatedAt, CreatedAt, []);
    }

    public static QuizContent SingleChoiceQuiz(
        string title = "Ready quiz",
        string prompt = "Pick one",
        bool markCorrect = true)
    {
        var questionId = Guid.NewGuid();
        var choices = new[]
        {
            new ChoiceContent(Guid.NewGuid(), "A", markCorrect),
            new ChoiceContent(Guid.NewGuid(), "B", false)
        };

        return new QuizContent(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            [new QuestionContent(questionId, prompt, QuestionType.SingleChoice, string.Empty, choices)]);
    }

    public static QuestionContent SingleChoiceQuestion(
        string prompt = "Pick one",
        bool firstCorrect = true,
        bool secondCorrect = false)
    {
        return new QuestionContent(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), "A", firstCorrect),
                new ChoiceContent(Guid.NewGuid(), "B", secondCorrect)
            ]);
    }

}
