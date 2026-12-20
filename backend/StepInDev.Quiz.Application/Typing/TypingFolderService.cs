using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingFolderService : ITypingFolderService
{
    private readonly ITypingTextRepository _repository;
    private readonly TimeProvider _timeProvider;

    public TypingFolderService(ITypingTextRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<TypingFolderSummary>> List(CancellationToken cancellationToken = default) =>
        _repository.ListFolders(cancellationToken);

    public async Task<Guid> Create(string name, CancellationToken cancellationToken = default)
    {
        var folder = TypingFolder.Create(name, _timeProvider);
        await EnsureUniqueName(folder.Name, excludingId: null, cancellationToken);
        await _repository.AddFolder(folder, cancellationToken);
        return folder.Id;
    }

    public async Task Rename(Guid id, string name, CancellationToken cancellationToken = default)
    {
        var folder = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new TypingFolderNotFoundException(id);

        var normalized = TypingFolder.RequireName(name);
        await EnsureUniqueName(normalized, excludingId: id, cancellationToken);
        folder.Rename(normalized, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var folder = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new TypingFolderNotFoundException(id);

        await _repository.RemoveTextsInFolder(id, cancellationToken);
        await _repository.RemoveFolder(folder, cancellationToken);
    }

    private async Task EnsureUniqueName(string name, Guid? excludingId, CancellationToken cancellationToken)
    {
        var existing = await _repository.FindFolderByName(name, cancellationToken);
        if (existing is not null && existing.Id != excludingId)
        {
            throw new InvalidTypingTextException($"Папка «{name}» уже существует.");
        }
    }
}
