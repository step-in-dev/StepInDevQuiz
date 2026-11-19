namespace StepInDev.Quiz.Application.Crosswords;

public interface ICrosswordFolderService
{
    Task<IReadOnlyList<CrosswordFolderSummary>> List(CancellationToken cancellationToken = default);

    Task<Guid> Create(string name, CancellationToken cancellationToken = default);

    Task Rename(Guid id, string name, CancellationToken cancellationToken = default);

    Task Delete(Guid id, CancellationToken cancellationToken = default);
}
