using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public interface ITypingTextService
{
    Task<Guid> Create(
        string title,
        TypingLanguage language,
        string body,
        Guid? folderId,
        CancellationToken cancellationToken = default);

    Task Update(
        Guid id,
        string title,
        TypingLanguage language,
        string body,
        TypingMode mode = TypingMode.Practice,
        bool allowHints = false,
        CancellationToken cancellationToken = default);

    Task<Guid> DuplicateBuiltIn(
        string builtInId,
        Guid? folderId,
        CancellationToken cancellationToken = default);

    Task<TypingTextDetails> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingTextLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default);

    Task Rename(Guid id, string title, CancellationToken cancellationToken = default);

    Task MoveToFolder(Guid textId, Guid? folderId, CancellationToken cancellationToken = default);

    Task Delete(Guid id, CancellationToken cancellationToken = default);

    Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default);
}
