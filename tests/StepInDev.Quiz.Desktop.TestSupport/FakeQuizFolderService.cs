using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeQuizFolderService : IQuizFolderService
{
    private readonly List<QuizFolderSummary> _folders = [];

    public TaskCompletionSource<bool>? ListEntered { get; set; }

    public TaskCompletionSource<bool>? HoldList { get; set; }

    public void Seed(QuizFolderSummary folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        _folders.Add(folder);
    }

    public async Task<IReadOnlyList<QuizFolderSummary>> List(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ListEntered?.TrySetResult(true);
        if (HoldList is not null)
        {
            await HoldList.Task.WaitAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return _folders.ToList();
    }

    public Task<Guid> Create(string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = Guid.NewGuid();
        _folders.Add(new QuizFolderSummary(id, name, DateTimeOffset.UtcNow));
        return Task.FromResult(id);
    }

    public Task Rename(Guid id, string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var index = _folders.FindIndex(folder => folder.Id == id);
        if (index < 0)
        {
            throw new InvalidOperationException($"Folder {id} was not found.");
        }

        _folders[index] = _folders[index] with { Name = name };
        return Task.CompletedTask;
    }

    public Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _folders.RemoveAll(folder => folder.Id == id);
        return Task.CompletedTask;
    }
}
