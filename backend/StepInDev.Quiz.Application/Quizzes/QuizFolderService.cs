using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizFolderService : IQuizFolderService
{
    private readonly IQuizRepository _repository;
    private readonly TimeProvider _timeProvider;

    public QuizFolderService(IQuizRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<QuizFolderSummary>> List(CancellationToken cancellationToken = default)
    {
        return _repository.ListFolders(cancellationToken);
    }

    public async Task<Guid> Create(string name, CancellationToken cancellationToken = default)
    {
        var folder = QuizFolder.Create(name, _timeProvider);
        await EnsureUniqueName(folder.Name, excludingId: null, cancellationToken);
        await _repository.AddFolder(folder, cancellationToken);
        return folder.Id;
    }

    public async Task Rename(Guid id, string name, CancellationToken cancellationToken = default)
    {
        var folder = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new QuizFolderNotFoundException(id);

        var normalized = QuizFolder.RequireName(name);
        await EnsureUniqueName(normalized, excludingId: id, cancellationToken);
        folder.Rename(normalized, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var folder = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new QuizFolderNotFoundException(id);

        await _repository.ClearFolderAssignments(id, _timeProvider.GetUtcNow(), cancellationToken);
        await _repository.RemoveFolder(folder, cancellationToken);
    }

    private async Task EnsureUniqueName(string name, Guid? excludingId, CancellationToken cancellationToken)
    {
        var existing = await _repository.FindFolderByName(name, cancellationToken);
        if (existing is not null && existing.Id != excludingId)
        {
            throw new InvalidQuizException($"Папка «{name}» уже существует.");
        }
    }
}
