using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingRunService : ITypingRunService
{
    private const string RunNotFoundMessage = "Группа не найдена.";
    private readonly ITypingTextRepository _texts;
    private readonly ITypingRunRepository _runs;
    private readonly TimeProvider _timeProvider;

    public TypingRunService(
        ITypingTextRepository texts,
        ITypingRunRepository runs,
        TimeProvider timeProvider)
    {
        _texts = texts;
        _runs = runs;
        _timeProvider = timeProvider;
    }

    public async Task<TypingRunsOverview> ListByTextId(
        Guid typingTextId,
        CancellationToken cancellationToken = default)
    {
        EnsureTextId(typingTextId);
        var rows = await _runs.ListRunSummaries(typingTextId, cancellationToken);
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

        return new TypingRunsOverview(summaries, lastAttemptAt);
    }

    public async Task<TypingRunSummary> StartNewRun(
        Guid typingTextId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        EnsureTextId(typingTextId);
        _ = await _texts.GetById(typingTextId, cancellationToken)
            ?? throw new TypingTextNotFoundException(typingTextId);
        var run = await _runs.StartNewRun(typingTextId, name, _timeProvider.GetUtcNow(), cancellationToken);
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

    public async Task<int> MoveAttempts(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = AttemptIdList.NormalizeOrThrow(attemptIds);
        if (targetRunId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        return await _runs.MoveAttemptsToRun(distinctIds, targetRunId, cancellationToken);
    }

    public async Task<TypingRunMoveResult> MoveAttemptsToNewRun(
        IReadOnlyList<Guid> attemptIds,
        string? name,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = AttemptIdList.NormalizeOrThrow(attemptIds);
        var (newRun, movedCount, submittedCount, latestActivityAt) =
            await _runs.MoveAttemptsToNewRun(distinctIds, name, cancellationToken);
        var summary = ToSummary(newRun, movedCount, submittedCount, latestActivityAt);
        return new TypingRunMoveResult(summary, movedCount);
    }

    private async Task<TypingRun> LoadRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        if (runId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        return await _runs.GetById(runId, cancellationToken)
            ?? throw new QuizAttemptInvalidException(RunNotFoundMessage);
    }

    private static TypingRunSummary ToSummary(TypingRunListRow row) =>
        new(row.Id, row.TypingTextId, row.Name, row.CreatedAt, row.IsActive,
            row.AttemptCount, row.SubmittedCount, row.LatestActivityAt);

    private static TypingRunSummary ToSummary(
        TypingRun run,
        int attemptCount,
        int submittedCount,
        DateTimeOffset? latestActivityAt) =>
        new(run.Id, run.TypingTextId, run.Name, run.CreatedAt, run.IsActive,
            attemptCount, submittedCount, latestActivityAt);

    private static void EnsureTextId(Guid typingTextId)
    {
        if (typingTextId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор текста.", nameof(typingTextId));
        }
    }
}
