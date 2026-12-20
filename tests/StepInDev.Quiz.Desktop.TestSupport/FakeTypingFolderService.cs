using StepInDev.Quiz.Application.Typing;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeTypingFolderService : ITypingFolderService
{
    private readonly List<TypingFolderSummary> _folders = [];
    private readonly FakeTypingTextService? _texts;

    public FakeTypingFolderService(FakeTypingTextService? texts = null) => _texts = texts;

    public TaskCompletionSource<bool>? ListEntered { get; set; }

    public TaskCompletionSource<bool>? HoldList { get; set; }

    public void Seed(TypingFolderSummary folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        _folders.Add(folder);
    }

    public async Task<IReadOnlyList<TypingFolderSummary>> List(CancellationToken cancellationToken = default)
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
        _folders.Add(new TypingFolderSummary(id, name.Trim(), DateTimeOffset.UtcNow));
        return Task.FromResult(id);
    }

    public Task Rename(Guid id, string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var index = _folders.FindIndex(folder => folder.Id == id);
        if (index >= 0)
        {
            var existing = _folders[index];
            _folders[index] = existing with { Name = name.Trim(), UpdatedAt = DateTimeOffset.UtcNow };
        }

        return Task.CompletedTask;
    }

    public Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _texts?.RemoveTextsInFolder(id);
        _folders.RemoveAll(folder => folder.Id == id);
        return Task.CompletedTask;
    }
}
