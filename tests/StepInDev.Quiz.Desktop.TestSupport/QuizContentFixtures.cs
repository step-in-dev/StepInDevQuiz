using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.TestSupport;

public static class QuizContentFixtures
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

    public static QuizContent OrderQuiz(
        string title = "Order quiz",
        string prompt = "Расставьте шаги по порядку")
    {
        var steps = Enumerable.Range(0, QuizLimits.MinOrderSteps)
            .Select(i => new ChoiceContent(Guid.NewGuid(), $"Шаг {i + 1}", false))
            .ToArray();

        return new QuizContent(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            [new QuestionContent(Guid.NewGuid(), prompt, QuestionType.Order, string.Empty, steps)]);
    }

    public static QuizContent MatchingQuiz(
        string title = "Matching quiz",
        string prompt = "Соотнесите пары")
    {
        var pairs = Enumerable.Range(0, QuizLimits.MinMatchingPairs)
            .Select(i => new ChoiceContent(Guid.NewGuid(), $"Термин {i + 1}", false, $"Значение {i + 1}"))
            .ToArray();

        return new QuizContent(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            [new QuestionContent(Guid.NewGuid(), prompt, QuestionType.Matching, string.Empty, pairs)]);
    }

    public static QuizContent OpenTextQuiz(
        string title = "Open text quiz",
        string prompt = "Столица Франции?",
        string acceptedAnswer = "Париж",
        OpenTextRule? openTextRule = null)
    {
        return new QuizContent(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    prompt,
                    QuestionType.OpenText,
                    acceptedAnswer,
                    [],
                    OpenTextRule: openTextRule)
            ]);
    }

    public static QuizContent ManyQuestionsQuiz(
        int count,
        string title = "Large quiz",
        string promptPrefix = "Question")
    {
        var questions = Enumerable.Range(0, count)
            .Select(i => SingleChoiceQuestion($"{promptPrefix} {i + 1}"))
            .ToArray();

        return new QuizContent(
            Guid.NewGuid(),
            title,
            "AAAA2B",
            CreatedAt,
            CreatedAt,
            questions);
    }
}
