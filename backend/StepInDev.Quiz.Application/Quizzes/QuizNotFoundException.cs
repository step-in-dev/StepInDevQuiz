namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizNotFoundException : Exception
{
    public QuizNotFoundException()
    {
    }

    public QuizNotFoundException(string message)
        : base(message)
    {
    }

    public QuizNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public QuizNotFoundException(Guid quizId)
        : base($"Тест «{quizId}» не найден.")
    {
        QuizId = quizId;
    }

    private QuizNotFoundException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public static QuizNotFoundException ForCode(string code)
    {
        return new QuizNotFoundException(code, $"Тест с кодом «{code}» не найден.");
    }

    public Guid QuizId { get; }

    public string? Code { get; }
}
