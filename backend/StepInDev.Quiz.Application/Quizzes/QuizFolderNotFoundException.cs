namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizFolderNotFoundException : Exception
{
    public QuizFolderNotFoundException()
    {
    }

    public QuizFolderNotFoundException(string message)
        : base(message)
    {
    }

    public QuizFolderNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public QuizFolderNotFoundException(Guid folderId)
        : base($"Папка «{folderId}» не найдена.")
    {
        FolderId = folderId;
    }

    public Guid FolderId { get; }
}
