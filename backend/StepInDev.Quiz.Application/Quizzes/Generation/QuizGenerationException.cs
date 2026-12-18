namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizGenerationException : Exception
{
    public const string EmptyResponseMessage = "Модель вернула пустой ответ.";

    public bool IsEmptyResponse { get; init; }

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

    public static QuizGenerationException EmptyResponse() =>
        new(EmptyResponseMessage) { IsEmptyResponse = true };
}
