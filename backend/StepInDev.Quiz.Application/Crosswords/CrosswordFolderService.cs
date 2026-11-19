using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordFolderService : ICrosswordFolderService
{
    private readonly ICrosswordRepository _repository;
    private readonly TimeProvider _timeProvider;

    public CrosswordFolderService(ICrosswordRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<CrosswordFolderSummary>> List(CancellationToken cancellationToken = default) =>
        _repository.ListFolders(cancellationToken);

    public async Task<Guid> Create(string name, CancellationToken cancellationToken = default)
    {
        var folder = CrosswordFolder.Create(name, _timeProvider);
        await EnsureUniqueName(folder.Name, excludingId: null, cancellationToken);
        await _repository.AddFolder(folder, cancellationToken);
        return folder.Id;
    }

    public async Task Rename(Guid id, string name, CancellationToken cancellationToken = default)
    {
        var folder = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new CrosswordFolderNotFoundException(id);

        var normalized = CrosswordFolder.RequireName(name);
        await EnsureUniqueName(normalized, excludingId: id, cancellationToken);
        folder.Rename(normalized, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var folder = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new CrosswordFolderNotFoundException(id);

        await _repository.RemoveCrosswordsInFolder(id, cancellationToken);
        await _repository.RemoveFolder(folder, cancellationToken);
    }

    private async Task EnsureUniqueName(string name, Guid? excludingId, CancellationToken cancellationToken)
    {
        var existing = await _repository.FindFolderByName(name, cancellationToken);
        if (existing is not null && existing.Id != excludingId)
        {
            throw new InvalidCrosswordException($"Папка «{name}» уже существует.");
        }
    }
}
