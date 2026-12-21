using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeQuizAttemptRepository : IQuizAttemptRepository
{
    private readonly Dictionary<Guid, QuizAttempt> _items = [];

    /// <summary>
    /// When true, <see cref="GetById"/> always returns null so two concurrent recreate
    /// submits both take the Add path (second Add hits the duplicate-id conflict).
    /// </summary>
    public bool HideExistingForGet { get; set; }

    public IReadOnlyList<QuizAttempt> Items => _items.Values.ToList();

    public int RemoveByRunId(Guid runId)
    {
        var ids = _items.Values
            .Where(attempt => attempt.RunId == runId)
            .Select(attempt => attempt.Id)
            .ToList();
        foreach (var id in ids)
        {
            _items.Remove(id);
        }

        return ids.Count;
    }

    public Task Add(QuizAttempt attempt, CancellationToken cancellationToken = default)
    {
        if (!_items.TryAdd(attempt.Id, attempt))
        {
            throw new QuizAttemptConflictException();
        }

        return Task.CompletedTask;
    }

    public Task<QuizAttempt?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        if (HideExistingForGet)
        {
            return Task.FromResult<QuizAttempt?>(null);
        }

        _items.TryGetValue(id, out var attempt);
        return Task.FromResult(attempt);
    }

    public Task<IReadOnlyList<QuizAttemptListRow>> ListByQuizId(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizAttemptListRow> attempts = _items.Values
            .Where(attempt => attempt.QuizId == quizId)
            .Where(attempt => runId is null || attempt.RunId == runId.Value)
            .OrderByDescending(attempt => attempt.OpenedAt)
            .Select(attempt => new QuizAttemptListRow(
                attempt.Id,
                attempt.FullName,
                attempt.Status,
                attempt.OpenedAt,
                attempt.SubmittedAt,
                attempt.Correct,
                attempt.Total,
                attempt.FocusLossCount,
                attempt.ClientIpAddress,
                attempt.ProgressUpdatedAt,
                attempt.CurrentQuestion,
                attempt.QuestionCount,
                attempt.RunId,
                attempt.ClientHostName))
            .ToList();
        return Task.FromResult(attempts);
    }

    public Task<IReadOnlyList<QuizAttemptSnapshotRow>> ListSubmittedDetailsByQuizId(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizAttemptSnapshotRow> attempts = _items.Values
            .Where(attempt =>
                attempt.QuizId == quizId
                && attempt.Status == QuizAttemptStatus.Submitted
                && attempt.SubmittedAt is not null)
            .Where(attempt => runId is null || attempt.RunId == runId.Value)
            .OrderByDescending(attempt => attempt.SubmittedAt)
            .Select(attempt => new QuizAttemptSnapshotRow(
                attempt.Id,
                attempt.SubmittedAt!.Value,
                attempt.AnswersJson,
                attempt.GradeJson,
                attempt.QuizSnapshotJson))
            .ToList();
        return Task.FromResult(attempts);
    }

    public Task<IReadOnlyList<QuizAttempt>> ListSubmittedByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizAttempt> attempts = _items.Values
            .Where(attempt =>
                attempt.QuizId == quizId
                && attempt.Status == QuizAttemptStatus.Submitted)
            .OrderByDescending(attempt => attempt.SubmittedAt)
            .ToList();
        return Task.FromResult(attempts);
    }

    public Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_items.Remove(id));
    }

    public Task<int> DeleteByIds(
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        var deleted = distinctIds.Count(_items.Remove);
        return Task.FromResult(deleted);
    }

    public Task<int> DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default)
    {
        var ids = _items.Values
            .Where(attempt => attempt.QuizId == quizId)
            .Select(attempt => attempt.Id)
            .ToList();
        foreach (var id in ids)
        {
            _items.Remove(id);
        }

        return Task.FromResult(ids.Count);
    }

    public Task SaveChanges(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Runs after <see cref="GetById"/> has already returned an opened attempt, so tests can
    /// submit on another path before the progress UPDATE.
    /// </summary>
    public Func<Task>? BeforeUpdateProgressIfOpened { get; set; }

    public async Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        QuizAttemptProgress progress,
        CancellationToken cancellationToken = default)
    {
        if (BeforeUpdateProgressIfOpened is not null)
        {
            await BeforeUpdateProgressIfOpened();
        }

        if (!_items.TryGetValue(id, out var attempt)
            || attempt.Status != QuizAttemptStatus.Opened)
        {
            return false;
        }

        attempt.SaveProgress(progress);
        return true;
    }

    public Task<bool> TryUpdateFullName(
        Guid id,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        if (!_items.TryGetValue(id, out var attempt))
        {
            return Task.FromResult(false);
        }

        attempt.Rename(fullName);
        return Task.FromResult(true);
    }

    public Task<bool> TryUpdateClientHostName(
        Guid id,
        string expectedIpAddress,
        string hostName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedIpAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        var trimmedIp = expectedIpAddress.Trim();
        var trimmedHost = hostName.Trim();
        if (!_items.TryGetValue(id, out var attempt)
            || !string.Equals(attempt.ClientIpAddress, trimmedIp, StringComparison.Ordinal)
            || string.Equals(attempt.ClientHostName, trimmedHost, StringComparison.Ordinal))
        {
            return Task.FromResult(false);
        }

        attempt.SetClientHostName(trimmedHost);
        return Task.FromResult(true);
    }
}
