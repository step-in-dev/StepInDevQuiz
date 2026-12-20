using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Abstractions;

public interface ITypingTextRepository
{
    Task Add(TypingText text, CancellationToken cancellationToken = default);

    Task<TypingText?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<TypingText?> GetByCode(string code, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTaken(
        string code,
        Guid? exceptTypingTextId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingTextLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingText>> ListAllCustom(CancellationToken cancellationToken = default);

    Task AddFolder(TypingFolder folder, CancellationToken cancellationToken = default);

    Task<TypingFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default);

    Task<TypingFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingFolderSummary>> ListFolders(CancellationToken cancellationToken = default);

    Task Remove(TypingText text, CancellationToken cancellationToken = default);

    Task RemoveTextsInFolder(Guid folderId, CancellationToken cancellationToken = default);

    Task RemoveFolder(TypingFolder folder, CancellationToken cancellationToken = default);

    Task<TypingCatalogConfig?> GetCatalogConfig(CancellationToken cancellationToken = default);

    Task AddCatalogConfig(TypingCatalogConfig config, CancellationToken cancellationToken = default);

    Task<bool> IsCatalogCodeTaken(string code, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);
}
