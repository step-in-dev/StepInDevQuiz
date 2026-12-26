using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordService : ICrosswordService
{
    private readonly ICrosswordRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly IJoinCodeService? _joinCodes;
    private readonly IBuiltInCrosswords? _builtIn;

    public CrosswordService(
        ICrosswordRepository repository,
        TimeProvider timeProvider,
        IJoinCodeService? joinCodes = null,
        IBuiltInCrosswords? builtIn = null)
    {
        _repository = repository;
        _timeProvider = timeProvider;
        _joinCodes = joinCodes;
        _builtIn = builtIn;
    }

    public async Task<Guid> Create(
        string title,
        Guid? folderId,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layout);
        await EnsureFolderExists(folderId, cancellationToken);

        var code = await NextUniqueCode(cancellationToken);
        var crossword = Crossword.Create(title, folderId, layout, _timeProvider, code);
        await _repository.Add(crossword, cancellationToken);
        return crossword.Id;
    }

    public async Task<Guid> DuplicateBuiltIn(
        string builtInId,
        Guid? folderId,
        CancellationToken cancellationToken = default)
    {
        if (_builtIn is null || !_builtIn.TryGetById(builtInId, out var builtIn))
        {
            throw new CrosswordNotFoundException($"Встроенный кроссворд «{builtInId}» не найден.");
        }

        return await Create(builtIn.Title, folderId, builtIn.Layout, cancellationToken);
    }

    public async Task Update(
        Guid id,
        string title,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var crossword = await _repository.GetById(id, cancellationToken)
            ?? throw new CrosswordNotFoundException(id);

        crossword.Update(title, layout, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task<CrosswordDetails> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var crossword = await _repository.GetById(id, cancellationToken)
            ?? throw new CrosswordNotFoundException(id);

        return ToDetails(crossword);
    }

    public Task<IReadOnlyList<CrosswordLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default) =>
        _repository.ListLibrary(cancellationToken);

    public async Task Rename(Guid id, string title, CancellationToken cancellationToken = default)
    {
        var crossword = await _repository.GetById(id, cancellationToken)
            ?? throw new CrosswordNotFoundException(id);

        crossword.Rename(title, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task MoveToFolder(Guid crosswordId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        await EnsureFolderExists(folderId, cancellationToken);

        var crossword = await _repository.GetById(crosswordId, cancellationToken)
            ?? throw new CrosswordNotFoundException(crosswordId);

        crossword.MoveToFolder(folderId, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var crossword = await _repository.GetById(id, cancellationToken)
            ?? throw new CrosswordNotFoundException(id);

        await _repository.Remove(crossword, cancellationToken);
    }

    public async Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default)
    {
        var crossword = await _repository.GetById(id, cancellationToken)
            ?? throw new CrosswordNotFoundException(id);

        var code = await NextUniqueCode(cancellationToken);
        crossword.SetCode(code, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
        return crossword.Code;
    }

    private Task<string> NextUniqueCode(CancellationToken cancellationToken) =>
        _joinCodes is not null
            ? _joinCodes.GenerateUnique(cancellationToken)
            : JoinCodeService.GenerateUniqueAsync(
                _repository.IsCodeTaken,
                "Не удалось подобрать уникальный код кроссворда.",
                cancellationToken);

    private async Task EnsureFolderExists(Guid? folderId, CancellationToken cancellationToken)
    {
        if (folderId is not Guid id)
        {
            return;
        }

        _ = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new CrosswordFolderNotFoundException(id);
    }

    private static CrosswordDetails ToDetails(Crossword crossword) =>
        new(
            crossword.Id,
            crossword.Title,
            crossword.Code,
            crossword.FolderId,
            crossword.Layout,
            crossword.CreatedAt,
            crossword.UpdatedAt);
}
