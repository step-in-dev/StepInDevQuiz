namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordFolderNotFoundException : Exception
{
    public CrosswordFolderNotFoundException()
    {
    }

    public CrosswordFolderNotFoundException(string message)
        : base(message)
    {
    }

    public CrosswordFolderNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public CrosswordFolderNotFoundException(Guid folderId)
        : base($"Папка «{folderId}» не найдена.")
    {
        FolderId = folderId;
    }

    public Guid FolderId { get; }
}
