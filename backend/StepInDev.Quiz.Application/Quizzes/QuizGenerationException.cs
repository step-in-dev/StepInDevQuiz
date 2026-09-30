namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizGenerationException : Exception
{
    public QuizGenerationException()
    {
    }

    public QuizGenerationException(string message)
        : base(message)
    {
    }

    public QuizGenerationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
