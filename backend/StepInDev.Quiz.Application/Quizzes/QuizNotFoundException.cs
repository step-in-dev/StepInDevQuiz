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
        : base($"Quiz '{quizId}' was not found.")
    {
        QuizId = quizId;
    }

    public Guid QuizId { get; }
}
