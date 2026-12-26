using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

public sealed class FakeTypingRunRepository : ITypingRunRepository
{
    private readonly FakeTypingAttemptRepository _attempts;

    public FakeTypingRunRepository(FakeTypingAttemptRepository attempts)
    {
        _attempts = attempts;
    }

    public List<TypingRun> Items { get; } = [];

    public Task<TypingRun?> GetById(Guid runId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(run => run.Id == runId));

    public Task<TypingRun?> GetActiveRun(Guid typingTextId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(run => run.TypingTextId == typingTextId && run.IsActive));

    public Task<TypingRun> EnsureActiveRun(
        Guid typingTextId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var existing = Items.FirstOrDefault(run => run.TypingTextId == typingTextId && run.IsActive);
        if (existing is not null)
        {
            return Task.FromResult(existing);
        }

        var created = TypingRun.Create(typingTextId, name: null, now, isActive: true);
        Items.Add(created);
        return Task.FromResult(created);
    }

    public Task<TypingRun> StartNewRun(
        Guid typingTextId,
        string? name,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        foreach (var run in Items.Where(run => run.TypingTextId == typingTextId && run.IsActive))
        {
            run.SetActive(false);
        }

        var created = TypingRun.Create(typingTextId, name, now, isActive: true);
        Items.Add(created);
        return Task.FromResult(created);
    }

    public Task<bool> DeleteRun(Guid runId, CancellationToken cancellationToken = default)
    {
        var target = Items.FirstOrDefault(run => run.Id == runId);
        if (target is null)
        {
            return Task.FromResult(false);
        }

        _attempts.Items.RemoveAll(attempt => attempt.RunId == runId);
        Items.Remove(target);
        if (target.IsActive)
        {
            var next = Items
                .Where(run => run.TypingTextId == target.TypingTextId)
                .OrderByDescending(run => run.CreatedAt)
                .FirstOrDefault();
            next?.SetActive(true);
        }

        return Task.FromResult(true);
    }

    public Task<bool> SetActiveRun(Guid runId, CancellationToken cancellationToken = default)
    {
        var target = Items.FirstOrDefault(run => run.Id == runId);
        if (target is null)
        {
            return Task.FromResult(false);
        }

        foreach (var run in Items.Where(run => run.TypingTextId == target.TypingTextId))
        {
            run.SetActive(run.Id == runId);
        }

        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<TypingRunListRow>> ListRunSummaries(
        Guid typingTextId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TypingRunListRow> rows = Items
            .Where(run => run.TypingTextId == typingTextId)
            .Select(run =>
            {
                var attempts = _attempts.Items.Where(a => a.RunId == run.Id).ToList();
                var submitted = attempts.Count(a => a.Status == QuizAttemptStatus.Submitted);
                var latest = attempts.Count == 0
                    ? (DateTimeOffset?)null
                    : attempts.Max(a => a.SubmittedAt ?? a.OpenedAt);
                return new TypingRunListRow(
                    run.Id, run.TypingTextId, run.Name, run.CreatedAt, run.IsActive,
                    attempts.Count, submitted, latest);
            })
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<int> MoveAttemptsToRun(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var target = Items.FirstOrDefault(run => run.Id == targetRunId)
            ?? throw new QuizAttemptInvalidException("Группа не найдена.");
        var moved = 0;
        foreach (var id in attemptIds)
        {
            var attempt = _attempts.Items.FirstOrDefault(a => a.Id == id)
                ?? throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
            if (attempt.TypingTextId != target.TypingTextId)
            {
                throw new QuizAttemptInvalidException("Попытку можно перенести только в группу этого же текста.");
            }

            if (attempt.RunId != targetRunId)
            {
                attempt.AssignRun(targetRunId);
                moved++;
            }
        }

        return Task.FromResult(moved);
    }

    public Task<(TypingRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        MoveAttemptsToNewRun(
            IReadOnlyList<Guid> attemptIds,
            string? name,
            CancellationToken cancellationToken = default)
    {
        var found = _attempts.Items.Where(a => attemptIds.Contains(a.Id)).ToList();
        if (found.Count != attemptIds.Count)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }

        var textId = found[0].TypingTextId;
        var hasActive = Items.Any(run => run.TypingTextId == textId && run.IsActive);
        var created = TypingRun.Create(textId, name, found.Min(a => a.OpenedAt), isActive: !hasActive);
        Items.Add(created);
        foreach (var attempt in found)
        {
            attempt.AssignRun(created.Id);
        }

        var submitted = found.Count(a => a.Status == QuizAttemptStatus.Submitted);
        var latest = (DateTimeOffset?)found.Max(a => a.SubmittedAt ?? a.OpenedAt);
        return Task.FromResult((created, found.Count, submitted, latest));
    }

    public Task SaveChanges(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
