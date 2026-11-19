using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordService : ICrosswordService
{
    private readonly ICrosswordRepository _repository;
    private readonly TimeProvider _timeProvider;

    public CrosswordService(ICrosswordRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> Create(
        string title,
        Guid? folderId,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layout);
        await EnsureFolderExists(folderId, cancellationToken);

        var crossword = Crossword.Create(title, folderId, layout, _timeProvider);
        await _repository.Add(crossword, cancellationToken);
        return crossword.Id;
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
            crossword.FolderId,
            crossword.Layout,
            crossword.CreatedAt,
            crossword.UpdatedAt);
}
