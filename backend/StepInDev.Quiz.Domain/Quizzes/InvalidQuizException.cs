namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class InvalidQuizException : Exception
{
    public InvalidQuizException()
    {
    }

    public InvalidQuizException(string message)
        : base(message)
    {
    }

    public InvalidQuizException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
