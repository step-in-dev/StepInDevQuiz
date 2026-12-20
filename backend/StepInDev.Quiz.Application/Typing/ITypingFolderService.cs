namespace StepInDev.Quiz.Application.Typing;

public interface ITypingFolderService
{
    Task<IReadOnlyList<TypingFolderSummary>> List(CancellationToken cancellationToken = default);

    Task<Guid> Create(string name, CancellationToken cancellationToken = default);

    Task Rename(Guid id, string name, CancellationToken cancellationToken = default);

    Task Delete(Guid id, CancellationToken cancellationToken = default);
}
