using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizRunService : IQuizRunService
{
    private const string RunNotFoundMessage = "Группа не найдена.";


    private readonly IQuizRepository _quizzes;
    private readonly IQuizRunRepository _runs;
    private readonly TimeProvider _timeProvider;

    public QuizRunService(
        IQuizRepository quizzes,
        IQuizRunRepository runs,
        TimeProvider timeProvider)
    {
        _quizzes = quizzes;
        _runs = runs;
        _timeProvider = timeProvider;
    }

    public async Task<QuizRunsOverview> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        EnsureQuizId(quizId);
        var rows = await _runs.ListRunSummaries(quizId, cancellationToken);
        var summaries = rows
            .Select(ToSummary)
            .OrderByDescending(run => run.IsActive)
            .ThenByDescending(run => run.CreatedAt)
            .ToList();
        DateTimeOffset? lastAttemptAt = null;
        foreach (var run in summaries)
        {
            if (run.LatestActivityAt is DateTimeOffset at
                && (lastAttemptAt is null || at > lastAttemptAt.Value))
            {
                lastAttemptAt = at;
            }
        }

        return new QuizRunsOverview(summaries, lastAttemptAt);
    }

    public async Task<QuizRunSummary> StartNewRun(
        Guid quizId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        EnsureQuizId(quizId);
        _ = await _quizzes.GetById(quizId, cancellationToken)
            ?? throw new QuizNotFoundException(quizId);
        var run = await _runs.StartNewRun(quizId, name, _timeProvider.GetUtcNow(), cancellationToken);
        return ToSummary(run, attemptCount: 0, submittedCount: 0, latestActivityAt: null);
    }

    public async Task RenameRun(
        Guid runId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        var run = await LoadRunAsync(runId, cancellationToken);
        run.Rename(name);
        await _runs.SaveChanges(cancellationToken);
    }

    public async Task DeleteRun(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        if (runId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        var deleted = await _runs.DeleteRun(runId, cancellationToken);
        if (!deleted)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }
    }

    public async Task SetActiveRun(
        Guid runId,
        CancellationToken cancellationToken = default)
    {
        if (runId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        var activated = await _runs.SetActiveRun(runId, cancellationToken);
        if (!activated)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }
    }

    public async Task MoveAttempt(
        Guid attemptId,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        if (attemptId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException("Попытка не найдена.");
        }

        if (targetRunId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        await _runs.MoveAttemptToRun(attemptId, targetRunId, cancellationToken);
    }

    public async Task<int> MoveAttempts(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = DistinctIdsOrThrow(attemptIds);
        if (targetRunId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        return await _runs.MoveAttemptsToRun(distinctIds, targetRunId, cancellationToken);
    }

    public async Task<QuizRunSplitResult> MoveAttemptsToNewRun(
        IReadOnlyList<Guid> attemptIds,
        string? name,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = DistinctIdsOrThrow(attemptIds);
        var (newRun, movedCount, submittedCount, latestActivityAt) =
            await _runs.MoveAttemptsToNewRun(
                distinctIds, name, _timeProvider.GetUtcNow(), cancellationToken);
        var summary = ToSummary(newRun, movedCount, submittedCount, latestActivityAt);
        return new QuizRunSplitResult(summary, movedCount);
    }

    private static List<Guid> DistinctIdsOrThrow(IReadOnlyList<Guid> attemptIds)
    {
        ArgumentNullException.ThrowIfNull(attemptIds);
        if (attemptIds.Count == 0 || attemptIds.Contains(Guid.Empty))
        {
            throw new QuizAttemptInvalidException("Попытка не найдена.");
        }

        return attemptIds.Distinct().ToList();
    }

    public async Task<QuizRunSplitResult> SplitFromAttempt(
        Guid pivotAttemptId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        if (pivotAttemptId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException("Попытка не найдена.");
        }

        var (newRun, movedCount, submittedCount, latestActivityAt) =
            await _runs.SplitAttemptsToNewRun(pivotAttemptId, name, cancellationToken);
        var summary = ToSummary(newRun, movedCount, submittedCount, latestActivityAt);
        return new QuizRunSplitResult(summary, movedCount);
    }

    private async Task<QuizRun> LoadRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        if (runId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        return await _runs.GetById(runId, cancellationToken)
            ?? throw new QuizAttemptInvalidException(RunNotFoundMessage);
    }

    private static QuizRunSummary ToSummary(QuizRunListRow row) =>
        new(row.Id, row.QuizId, row.Name, row.CreatedAt, row.IsActive,
            row.AttemptCount, row.SubmittedCount, row.LatestActivityAt);

    private static QuizRunSummary ToSummary(
        QuizRun run,
        int attemptCount,
        int submittedCount,
        DateTimeOffset? latestActivityAt) =>
        new(run.Id, run.QuizId, run.Name, run.CreatedAt, run.IsActive,
            attemptCount, submittedCount, latestActivityAt);

    private static void EnsureQuizId(Guid quizId)
    {
        if (quizId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор теста.", nameof(quizId));
        }
    }
}