namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizAttemptInvalidException : Exception
{
    public QuizAttemptInvalidException()
        : base("Нужна действительная попытка.")
    {
    }

    public QuizAttemptInvalidException(string message)
        : base(message)
    {
    }

    public QuizAttemptInvalidException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
