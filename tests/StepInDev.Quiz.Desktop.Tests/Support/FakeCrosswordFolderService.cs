using StepInDev.Quiz.Application.Crosswords;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeCrosswordFolderService : ICrosswordFolderService
{
    private readonly List<CrosswordFolderSummary> _folders = [];

    public void Seed(CrosswordFolderSummary folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        _folders.Add(folder);
    }

    public Task<IReadOnlyList<CrosswordFolderSummary>> List(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<CrosswordFolderSummary>>(_folders.ToList());
    }

    public Task<Guid> Create(string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = Guid.NewGuid();
        _folders.Add(new CrosswordFolderSummary(id, name.Trim(), DateTimeOffset.UtcNow));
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
        _folders.RemoveAll(folder => folder.Id == id);
        return Task.CompletedTask;
    }
}
