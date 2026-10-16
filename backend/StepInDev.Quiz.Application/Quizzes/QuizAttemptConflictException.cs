namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizAttemptConflictException : Exception
{
    public QuizAttemptConflictException()
        : base("Попытка уже отправлена.")
    {
    }

    public QuizAttemptConflictException(string message)
        : base(message)
    {
    }

    public QuizAttemptConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
