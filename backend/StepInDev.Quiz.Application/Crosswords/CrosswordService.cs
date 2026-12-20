using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordService : ICrosswordService
{
    private readonly ICrosswordRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly IJoinCodeService? _joinCodes;

    public CrosswordService(
        ICrosswordRepository repository,
        TimeProvider timeProvider,
        IJoinCodeService? joinCodes = null)
    {
        _repository = repository;
        _timeProvider = timeProvider;
        _joinCodes = joinCodes;
    }

    public async Task<Guid> Create(
        string title,
        Guid? folderId,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layout);
        await EnsureFolderExists(folderId, cancellationToken);

        var code = await NextUniqueCode(exceptCrosswordId: null, cancellationToken);
        var crossword = Crossword.Create(title, folderId, layout, _timeProvider, code);
        await _repository.Add(crossword, cancellationToken);
        return crossword.Id;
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

        var code = await NextUniqueCode(crossword.Id, cancellationToken);
        crossword.SetCode(code, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
        return crossword.Code;
    }

    private async Task<string> NextUniqueCode(Guid? exceptCrosswordId, CancellationToken cancellationToken)
    {
        if (_joinCodes is not null)
        {
            return await _joinCodes.GenerateUnique(
                exceptCrosswordId: exceptCrosswordId,
                cancellationToken: cancellationToken);
        }

        for (var attempt = 0; attempt < 16; attempt++)
        {
            var code = JoinCode.Generate();
            if (!await _repository.IsCodeTaken(code, exceptCrosswordId, cancellationToken)
                && !BuiltInTypingCodes.IsTaken(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код кроссворда.");
    }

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
