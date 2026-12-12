using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeQuizRunRepository : IQuizRunRepository
{
    private readonly Dictionary<Guid, QuizRun> _runs = [];
    private readonly FakeQuizAttemptRepository? _attempts;

    public FakeQuizRunRepository(FakeQuizAttemptRepository? attempts = null)
    {
        _attempts = attempts;
    }

    public static FakeQuizRunRepository For(IQuizAttemptRepository attempts) =>
        new(attempts as FakeQuizAttemptRepository);

    public Task<QuizRun?> GetById(Guid runId, CancellationToken cancellationToken = default)
    {
        _runs.TryGetValue(runId, out var run);
        return Task.FromResult(run);
    }

    public Task<QuizRun?> GetActiveRun(Guid quizId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_runs.Values.FirstOrDefault(run => run.QuizId == quizId && run.IsActive));

    public Task<QuizRun> EnsureActiveRun(
        Guid quizId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var active = _runs.Values.FirstOrDefault(run => run.QuizId == quizId && run.IsActive);
        if (active is not null)
        {
            return Task.FromResult(active);
        }

        var run = QuizRun.Create(quizId, null, now, isActive: true);
        _runs[run.Id] = run;
        return Task.FromResult(run);
    }

    public Task<QuizRun> StartNewRun(
        Guid quizId,
        string? name,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        foreach (var run in _runs.Values.Where(run => run.QuizId == quizId && run.IsActive))
        {
            run.SetActive(false);
        }

        var created = QuizRun.Create(quizId, name, now, isActive: true);
        _runs[created.Id] = created;
        return Task.FromResult(created);
    }

    public Task<bool> DeleteRun(Guid runId, CancellationToken cancellationToken = default)
    {
        if (!_runs.TryGetValue(runId, out var run))
        {
            return Task.FromResult(false);
        }

        var wasActive = run.IsActive;
        var quizId = run.QuizId;
        _runs.Remove(runId);
        _attempts?.RemoveByRunId(runId);
        if (wasActive)
        {
            var next = _runs.Values
                .Where(item => item.QuizId == quizId)
                .OrderByDescending(item => item.CreatedAt)
                .FirstOrDefault();
            next?.SetActive(true);
        }

        return Task.FromResult(true);
    }

    public Task<bool> SetActiveRun(Guid runId, CancellationToken cancellationToken = default)
    {
        if (!_runs.TryGetValue(runId, out var target))
        {
            return Task.FromResult(false);
        }

        foreach (var run in _runs.Values.Where(item => item.QuizId == target.QuizId))
        {
            run.SetActive(run.Id == runId);
        }

        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<QuizRunListRow>> ListRunSummaries(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        var attempts = _attempts?.Items.Where(item => item.QuizId == quizId).ToList() ?? [];
        IReadOnlyList<QuizRunListRow> rows = _runs.Values
            .Where(run => run.QuizId == quizId)
            .Select(run =>
            {
                var inRun = attempts.Where(item => item.RunId == run.Id).ToList();
                return new QuizRunListRow(
                    run.Id,
                    run.QuizId,
                    run.Name,
                    run.CreatedAt,
                    run.IsActive,
                    inRun.Count,
                    inRun.Count(item => item.Status == QuizAttemptStatus.Submitted),
                    inRun.Count == 0 ? null : inRun.Max(item => item.SubmittedAt ?? item.OpenedAt));
            })
            .ToList();
        return Task.FromResult(rows);
    }

    public Task MoveAttemptToRun(
        Guid attemptId,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var attempt = _attempts?.Items.FirstOrDefault(item => item.Id == attemptId)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");
        if (!_runs.TryGetValue(targetRunId, out var target))
        {
            throw new QuizAttemptInvalidException("Группа не найдена.");
        }

        if (attempt.QuizId != target.QuizId)
        {
            throw new QuizAttemptInvalidException(
                "Попытку можно перенести только в группу этого же теста.");
        }

        attempt.AssignRun(targetRunId);
        return Task.CompletedTask;
    }

    public Task<(QuizRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        SplitAttemptsToNewRun(
        Guid pivotAttemptId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        var pivot = _attempts?.Items.FirstOrDefault(item => item.Id == pivotAttemptId)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");
        if (pivot.RunId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException("У попытки нет группы.");
        }

        if (!_runs.TryGetValue(pivot.RunId, out var source))
        {
            throw new QuizAttemptInvalidException("Группа не найдена.");
        }

        var candidates = _attempts.Items
            .Where(item => item.QuizId == pivot.QuizId
                && item.RunId == pivot.RunId
                && item.OpenedAt >= pivot.OpenedAt)
            .ToList();
        var wasActive = source.IsActive;
        if (wasActive)
        {
            source.SetActive(false);
        }

        var created = QuizRun.Create(pivot.QuizId, name, pivot.OpenedAt, isActive: wasActive);
        _runs[created.Id] = created;
        foreach (var candidate in candidates)
        {
            candidate.AssignRun(created.Id);
        }

        var submitted = candidates.Count(item => item.Status == QuizAttemptStatus.Submitted);
        DateTimeOffset? latest = candidates.Count == 0 ? null : candidates.Max(item => item.SubmittedAt ?? item.OpenedAt);
        return Task.FromResult<(QuizRun, int, int, DateTimeOffset?)>((created, candidates.Count, submitted, latest));
    }

    public Task SaveChanges(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
