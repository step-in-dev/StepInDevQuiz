namespace StepInDev.Quiz.Desktop;

/// <summary>
/// Thrown after a quiz draft save failure has already been reported
/// (editor save indicator and, when needed, an error toast).
/// </summary>
public sealed class QuizSaveException : Exception
{
    public QuizSaveException()
    {
    }

    public QuizSaveException(string message)
        : base(message)
    {
    }

    public QuizSaveException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public QuizSaveException(Exception innerException)
        : base(RequireMessage(innerException), innerException)
    {
    }

    private static string RequireMessage(Exception innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);
        return innerException.Message;
    }
}
