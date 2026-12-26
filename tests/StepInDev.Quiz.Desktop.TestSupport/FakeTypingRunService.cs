using StepInDev.Quiz.Application.Typing;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeTypingRunService : ITypingRunService
{
    private readonly FakeTypingAttemptService _attempts;

    public FakeTypingRunService(FakeTypingAttemptService attempts)
    {
        _attempts = attempts;
    }

    public List<TypingRunSummary> Runs { get; } = [];

    public Func<Task>? OnBeforeMoveAttemptsToNewRun { get; set; }

    public Task<TypingRunsOverview> ListByTextId(
        Guid typingTextId,
        CancellationToken cancellationToken = default)
    {
        var list = Runs
            .Where(run => run.TypingTextId == typingTextId)
            .Select(WithCounts)
            .OrderByDescending(run => run.IsActive)
            .ThenByDescending(run => run.CreatedAt)
            .ToList();
        var latest = list.Count == 0 ? null : list.Max(run => run.LatestActivityAt);
        return Task.FromResult(new TypingRunsOverview(list, latest));
    }

    public Task<TypingRunSummary> StartNewRun(
        Guid typingTextId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        for (var i = 0; i < Runs.Count; i++)
        {
            if (Runs[i].TypingTextId == typingTextId && Runs[i].IsActive)
            {
                Runs[i] = Runs[i] with { IsActive = false };
            }
        }

        var created = new TypingRunSummary(
            Guid.NewGuid(), typingTextId, name?.Trim() ?? string.Empty,
            DateTimeOffset.UtcNow, IsActive: true, 0, null);
        Runs.Add(created);
        return Task.FromResult(created);
    }

    public Task RenameRun(Guid runId, string? name, CancellationToken cancellationToken = default)
    {
        var index = Runs.FindIndex(run => run.Id == runId);
        if (index >= 0)
        {
            Runs[index] = Runs[index] with { Name = name?.Trim() ?? string.Empty };
        }

        return Task.CompletedTask;
    }

    public Task DeleteRun(Guid runId, CancellationToken cancellationToken = default)
    {
        var target = Runs.FirstOrDefault(run => run.Id == runId);
        _attempts.Items.RemoveAll(attempt => attempt.RunId == runId);
        Runs.RemoveAll(run => run.Id == runId);
        if (target is { IsActive: true })
        {
            var latestIndex = Runs
                .Select((run, index) => (run, index))
                .Where(pair => pair.run.TypingTextId == target.TypingTextId)
                .OrderByDescending(pair => pair.run.CreatedAt)
                .Select(pair => (int?)pair.index)
                .FirstOrDefault();
            if (latestIndex is int idx)
            {
                Runs[idx] = Runs[idx] with { IsActive = true };
            }
        }

        return Task.CompletedTask;
    }

    public Task SetActiveRun(Guid runId, CancellationToken cancellationToken = default)
    {
        var target = Runs.FirstOrDefault(run => run.Id == runId);
        if (target is null)
        {
            return Task.CompletedTask;
        }

        for (var i = 0; i < Runs.Count; i++)
        {
            if (Runs[i].TypingTextId == target.TypingTextId)
            {
                Runs[i] = Runs[i] with { IsActive = Runs[i].Id == runId };
            }
        }

        return Task.CompletedTask;
    }

    public Task<int> MoveAttempts(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var moved = 0;
        for (var i = 0; i < _attempts.Items.Count; i++)
        {
            if (attemptIds.Contains(_attempts.Items[i].Id) && _attempts.Items[i].RunId != targetRunId)
            {
                _attempts.Items[i] = _attempts.Items[i] with { RunId = targetRunId };
                moved++;
            }
        }

        return Task.FromResult(moved);
    }

    public async Task<TypingRunMoveResult> MoveAttemptsToNewRun(
        IReadOnlyList<Guid> attemptIds,
        string? name,
        CancellationToken cancellationToken = default)
    {
        if (OnBeforeMoveAttemptsToNewRun is not null)
        {
            await OnBeforeMoveAttemptsToNewRun();
        }

        var sourceRunId = _attempts.Items.FirstOrDefault(a => attemptIds.Contains(a.Id))?.RunId;
        var textId = Runs.FirstOrDefault(r => r.Id == sourceRunId)?.TypingTextId
            ?? Runs.FirstOrDefault()?.TypingTextId
            ?? Guid.Empty;
        var created = new TypingRunSummary(
            Guid.NewGuid(), textId, name?.Trim() ?? string.Empty,
            DateTimeOffset.UtcNow, IsActive: Runs.All(r => r.TypingTextId != textId || !r.IsActive), 0, null);
        Runs.Add(created);
        var moved = 0;
        for (var i = 0; i < _attempts.Items.Count; i++)
        {
            if (attemptIds.Contains(_attempts.Items[i].Id))
            {
                _attempts.Items[i] = _attempts.Items[i] with { RunId = created.Id };
                moved++;
            }
        }

        var updated = WithCounts(created);
        return new TypingRunMoveResult(updated, moved);
    }

    private TypingRunSummary WithCounts(TypingRunSummary run)
    {
        var rows = _attempts.Items.Where(a => a.RunId == run.Id).ToList();
        var latest = rows.Count == 0 ? (DateTimeOffset?)null : rows.Max(a => a.SubmittedAt ?? a.OpenedAt);
        return run with { AttemptCount = rows.Count, LatestActivityAt = latest };
    }
}
