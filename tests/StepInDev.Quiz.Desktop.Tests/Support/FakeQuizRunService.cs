using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizRunService : IQuizRunService
{
    private readonly Dictionary<Guid, QuizRunsOverview> _byQuizId = [];

    public List<(Guid QuizId, string? Name)> StartNewCalls { get; } = [];

    public List<(Guid RunId, string? Name)> RenameCalls { get; } = [];

    public List<Guid> DeleteCalls { get; } = [];

    public List<Guid> SetActiveCalls { get; } = [];

    public List<(Guid AttemptId, Guid TargetRunId)> MoveCalls { get; } = [];

    public List<(Guid PivotAttemptId, string? Name)> SplitCalls { get; } = [];

    public QuizRunSummary? StartNewResult { get; set; }

    public QuizRunSplitResult? SplitResult { get; set; }

    public Exception? StartNewException { get; set; }

    public void Seed(Guid quizId, QuizRunsOverview overview) => _byQuizId[quizId] = overview;

    public Task<QuizRunsOverview> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_byQuizId.TryGetValue(quizId, out var overview)
            ? overview
            : new QuizRunsOverview([], null));

    public Task<QuizRunSummary> StartNewRun(
        Guid quizId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        StartNewCalls.Add((quizId, name));
        if (StartNewException is not null)
        {
            return Task.FromException<QuizRunSummary>(StartNewException);
        }

        return Task.FromResult(StartNewResult
            ?? new QuizRunSummary(Guid.NewGuid(), quizId, name ?? string.Empty,
                DateTimeOffset.UtcNow, true, 0, 0, null));
    }

    public Task RenameRun(Guid runId, string? name, CancellationToken cancellationToken = default)
    {
        RenameCalls.Add((runId, name));
        return Task.CompletedTask;
    }

    public Task DeleteRun(Guid runId, CancellationToken cancellationToken = default)
    {
        DeleteCalls.Add(runId);
        return Task.CompletedTask;
    }

    public Task SetActiveRun(Guid runId, CancellationToken cancellationToken = default)
    {
        SetActiveCalls.Add(runId);
        return Task.CompletedTask;
    }

    public Task MoveAttempt(
        Guid attemptId,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        MoveCalls.Add((attemptId, targetRunId));
        return Task.CompletedTask;
    }

    public Task<QuizRunSplitResult> SplitFromAttempt(
        Guid pivotAttemptId,
        string? name,
        CancellationToken cancellationToken = default)
    {
        SplitCalls.Add((pivotAttemptId, name));
        return Task.FromResult(SplitResult
            ?? new QuizRunSplitResult(
                new QuizRunSummary(Guid.NewGuid(), Guid.Empty, name ?? string.Empty,
                    DateTimeOffset.UtcNow, true, 1, 0, null),
                1));
    }
}
