using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeQuizRepository : IQuizRepository
{
    private readonly Dictionary<Guid, QuizAggregate> _items = [];
    private readonly Dictionary<Guid, QuizFolder> _folders = [];
    private readonly Dictionary<Guid, DateTimeOffset> _lastAttemptByQuiz = [];

    public void MarkHasAttempts(Guid quizId, DateTimeOffset lastAttemptAt) =>
        _lastAttemptByQuiz[quizId] = lastAttemptAt;

    public Task Add(QuizAggregate quiz, CancellationToken cancellationToken = default)
    {
        _items[quiz.Id] = quiz;
        return Task.CompletedTask;
    }

    public Task<QuizAggregate?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        _items.TryGetValue(id, out var quiz);
        return Task.FromResult(quiz);
    }

    public Task<QuizAggregate?> GetByCode(string code, CancellationToken cancellationToken = default)
    {
        var quiz = _items.Values.FirstOrDefault(item => item.Code == code);
        return Task.FromResult(quiz);
    }

    public Task<bool> IsCodeTaken(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(_items.Values.Any(item => item.Code == code));

    public Task<IReadOnlyList<QuizSummary>> ListSummaries(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizSummary> summaries = _items.Values
            .OrderByDescending(quiz => quiz.UpdatedAt)
            .Select(quiz => new QuizSummary(quiz.Id, quiz.Title, quiz.UpdatedAt))
            .ToList();
        return Task.FromResult(summaries);
    }

    public Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizLibraryEntry> entries = _items.Values
            .OrderByDescending(quiz => quiz.UpdatedAt)
            .Select(quiz => new QuizLibraryEntry(
                quiz.Id,
                quiz.Title,
                quiz.UpdatedAt,
                quiz.FolderId,
                quiz.CreatedAt,
                quiz.Code,
                quiz.Mode,
                _lastAttemptByQuiz.TryGetValue(quiz.Id, out var lastAttemptAt) ? lastAttemptAt : null))
            .ToList();
        return Task.FromResult(entries);
    }

    public Task AddFolder(QuizFolder folder, CancellationToken cancellationToken = default)
    {
        _folders[folder.Id] = folder;
        return Task.CompletedTask;
    }

    public Task<QuizFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default)
    {
        _folders.TryGetValue(id, out var folder);
        return Task.FromResult(folder);
    }

    public Task<QuizFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default)
    {
        var folder = _folders.Values.FirstOrDefault(item => item.Name == name);
        return Task.FromResult(folder);
    }

    public Task<IReadOnlyList<QuizFolderSummary>> ListFolders(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizFolderSummary> folders = _folders.Values
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(folder => new QuizFolderSummary(folder.Id, folder.Name, folder.UpdatedAt))
            .ToList();
        return Task.FromResult(folders);
    }

    public Task Remove(QuizAggregate quiz, CancellationToken cancellationToken = default)
    {
        _items.Remove(quiz.Id);
        return Task.CompletedTask;
    }

    public Task RemoveQuizzesInFolder(Guid folderId, CancellationToken cancellationToken = default)
    {
        var ids = _items.Values
            .Where(item => item.FolderId == folderId)
            .Select(item => item.Id)
            .ToList();

        foreach (var id in ids)
        {
            _items.Remove(id);
        }

        return Task.CompletedTask;
    }

    public Task RemoveFolder(QuizFolder folder, CancellationToken cancellationToken = default)
    {
        _folders.Remove(folder.Id);
        return Task.CompletedTask;
    }

    public Task SaveChanges(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
