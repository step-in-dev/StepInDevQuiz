using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizFolderService : IQuizFolderService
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

    public Task<Guid> Create(string name, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task Rename(Guid id, string name, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task Delete(Guid id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
