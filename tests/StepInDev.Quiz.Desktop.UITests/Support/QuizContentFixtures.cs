using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class QuizContentFixtures
{
    public static readonly DateTimeOffset CreatedAt = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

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

    public static QuizContent MultipleChoiceQuiz(
        string title = "Multiple choice quiz",
        string prompt = "Pick all that apply")
    {
        var questionId = Guid.NewGuid();
        var choices = new[]
        {
            new ChoiceContent(Guid.NewGuid(), "A", true),
            new ChoiceContent(Guid.NewGuid(), "B", true),
            new ChoiceContent(Guid.NewGuid(), "C", false),
        };

        return new QuizContent(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            [new QuestionContent(questionId, prompt, QuestionType.MultipleChoice, string.Empty, choices)]);
    }

    public static QuizContent TwoQuestionsQuiz(
        string title = "Two questions",
        string firstPrompt = "First",
        string secondPrompt = "Second")
    {
        return new QuizContent(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            [
                SingleChoiceQuestion(firstPrompt),
                SingleChoiceQuestion(secondPrompt),
            ]);
    }

    public static QuestionContent SingleChoiceQuestion(string prompt)
    {
        return new QuestionContent(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), "A", true),
                new ChoiceContent(Guid.NewGuid(), "B", false),
            ]);
    }
}
