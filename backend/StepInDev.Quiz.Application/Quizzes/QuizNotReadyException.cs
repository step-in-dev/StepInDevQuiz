using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizNotReadyException : Exception
{
    public QuizNotReadyException()
    {
        Issues = [];
    }

    public QuizNotReadyException(string message)
        : base(message)
    {
        Issues = [];
    }

    public QuizNotReadyException(string message, Exception innerException)
        : base(message, innerException)
    {
        Issues = [];
    }

    public QuizNotReadyException(Guid quizId, IReadOnlyList<QuizIssue> issues)
        : base(BuildMessage(issues))
    {
        QuizId = quizId;
        Issues = issues ?? [];
    }

    public Guid QuizId { get; }

    public IReadOnlyList<QuizIssue> Issues { get; }

    private static string BuildMessage(IReadOnlyList<QuizIssue> issues)
    {
        if (issues is null || issues.Count == 0)
        {
            return "Тест не готов к прохождению.";
        }

        return "Тест не готов к прохождению: " + string.Join(" ", issues.Select(issue => issue.Message));
    }
}
