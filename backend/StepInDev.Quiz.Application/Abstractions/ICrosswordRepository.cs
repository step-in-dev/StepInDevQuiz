using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Abstractions;

public interface ICrosswordRepository
{
    Task Add(Crossword crossword, CancellationToken cancellationToken = default);

    Task<Crossword?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<Crossword?> GetByCode(string code, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTaken(string code, Guid? exceptCrosswordId = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrosswordLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default);

    Task AddFolder(CrosswordFolder folder, CancellationToken cancellationToken = default);

    Task<CrosswordFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default);

    Task<CrosswordFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrosswordFolderSummary>> ListFolders(CancellationToken cancellationToken = default);

    Task Remove(Crossword crossword, CancellationToken cancellationToken = default);

    Task RemoveCrosswordsInFolder(Guid folderId, CancellationToken cancellationToken = default);

    Task RemoveFolder(CrosswordFolder folder, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);
}
