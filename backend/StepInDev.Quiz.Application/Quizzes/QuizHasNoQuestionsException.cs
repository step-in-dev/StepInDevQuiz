namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizHasNoQuestionsException : Exception
{
    public QuizHasNoQuestionsException()
    {
    }

    public QuizHasNoQuestionsException(string message)
        : base(message)
    {
    }

    public QuizHasNoQuestionsException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public QuizHasNoQuestionsException(Guid quizId)
        : base($"Quiz '{quizId}' has no questions.")
    {
        QuizId = quizId;
    }

    public Guid QuizId { get; }
}
