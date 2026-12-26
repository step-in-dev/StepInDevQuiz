using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public interface ICrosswordService
{
    Task<Guid> Create(
        string title,
        Guid? folderId,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default);

    Task<Guid> DuplicateBuiltIn(
        string builtInId,
        Guid? folderId,
        CancellationToken cancellationToken = default);

    Task Update(
        Guid id,
        string title,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default);

    Task<CrosswordDetails> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrosswordLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default);

    Task Rename(Guid id, string title, CancellationToken cancellationToken = default);

    Task MoveToFolder(Guid crosswordId, Guid? folderId, CancellationToken cancellationToken = default);

    Task Delete(Guid id, CancellationToken cancellationToken = default);

    Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default);
}
