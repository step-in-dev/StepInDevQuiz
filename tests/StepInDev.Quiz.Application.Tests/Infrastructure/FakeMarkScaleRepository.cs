using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeMarkScaleRepository : IMarkScaleRepository
{
    private readonly Dictionary<Guid, MarkScale> _scales = new();

    public FakeMarkScaleRepository(params MarkScale[] scales)
    {
        foreach (var scale in scales)
        {
            _scales[scale.Id] = scale;
        }
    }

    public Task<IReadOnlyList<MarkScale>> List(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<MarkScale>>(_scales.Values.ToList());
    }

    public Task<MarkScale?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _scales.TryGetValue(id, out var scale);
        return Task.FromResult(scale);
    }

    public Task<bool> Exists(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_scales.ContainsKey(id));
    }

    public Task<Guid?> GetDefaultId(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = _scales.Values.FirstOrDefault(scale => scale.IsDefaultForNewQuizzes)?.Id;
        return Task.FromResult(id);
    }

    public Task<MarkScale?> FindByName(string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Task.FromResult<MarkScale?>(null);
        }

        var key = MarkScale.NormalizeNameKey(trimmed);
        var match = _scales.Values.FirstOrDefault(scale => scale.NameNormalized == key);
        return Task.FromResult(match);
    }

    public Task Add(MarkScale scale, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scale);
        cancellationToken.ThrowIfCancellationRequested();
        _scales[scale.Id] = scale;
        return Task.CompletedTask;
    }

    public Task Remove(MarkScale scale, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scale);
        cancellationToken.ThrowIfCancellationRequested();
        _scales.Remove(scale.Id);
        return Task.CompletedTask;
    }

    public Task<int> CountQuizzesUsing(Guid markScaleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(0);
    }

    public Task SaveChanges(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public async Task InTransaction(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();
        await action(cancellationToken);
    }
}
