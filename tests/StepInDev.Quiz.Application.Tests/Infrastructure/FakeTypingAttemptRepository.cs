using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

public sealed class FakeTypingAttemptRepository : ITypingAttemptRepository
{
    public List<TypingAttempt> Items { get; } = [];

    public Task Add(TypingAttempt attempt, CancellationToken cancellationToken = default)
    {
        Items.Add(attempt);
        return Task.CompletedTask;
    }

    public Task<TypingAttempt?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var item = Items.FirstOrDefault(row => row.Id == id);
        return Task.FromResult(item is null ? null : CloneDetached(item));
    }

    private static TypingAttempt CloneDetached(TypingAttempt source)
    {
        var clone = TypingAttempt.Open(
            source.TypingTextId,
            source.FullName,
            source.OpenedAt,
            totalChars: source.TotalChars,
            id: source.Id,
            clientIpAddress: source.ClientIpAddress);
        if (source.RunId != Guid.Empty)
        {
            clone.AssignRun(source.RunId);
        }

        if (source.Status == QuizAttemptStatus.Opened
            && source.TypedChars is int typed
            && source.TotalChars is int total
            && source.ProgressUpdatedAt is DateTimeOffset updatedAt)
        {
            clone.SaveProgress(typed, total, updatedAt, source.ClientIpAddress);
        }
        else if (source.Status == QuizAttemptStatus.Submitted)
        {
            var weakChars = source.WeakChars?.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(token => token == "␣" ? " " : token)
                .ToList();
            clone.Submit(new TypingAttemptSubmissionData(
                source.ElapsedMs ?? 0,
                source.TotalKeystrokes ?? 0,
                source.CorrectKeystrokes ?? 0,
                source.ErrorCount ?? 0,
                weakChars,
                source.SubmittedAt ?? source.OpenedAt,
                source.ClientIpAddress));
        }

        clone.SetClientHostName(source.ClientHostName);
        return clone;
    }

    public Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TypingAttemptSummary> rows = Items
            .Where(item => item.TypingTextId == typingTextId && (runId is null || item.RunId == runId))
            .OrderByDescending(item => item.OpenedAt)
            .Select(item => new TypingAttemptSummary(
                item.Id,
                item.FullName,
                item.Status,
                item.OpenedAt,
                item.SubmittedAt,
                item.ProgressUpdatedAt,
                item.TypedChars,
                item.TotalChars,
                item.ElapsedMs,
                item.ErrorCount,
                item.Cpm,
                item.Accuracy,
                item.WeakChars,
                item.ClientIpAddress,
                item.ClientHostName,
                item.RunId))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default)
    {
        var removed = Items.RemoveAll(item => item.Id == id);
        return Task.FromResult(removed > 0);
    }

    public Task<int> DeleteByIds(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idSet = ids.ToHashSet();
        return Task.FromResult(Items.RemoveAll(item => idSet.Contains(item.Id)));
    }

    public Task<int> DeleteByTextId(Guid typingTextId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.RemoveAll(item => item.TypingTextId == typingTextId));

    public Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        int typedChars,
        int totalChars,
        DateTimeOffset timestamp,
        string? clientIpAddress,
        CancellationToken cancellationToken = default)
    {
        var attempt = Items.FirstOrDefault(item =>
            item.Id == id
            && item.Status == QuizAttemptStatus.Opened
            && (item.TypedChars == null || item.TypedChars <= typedChars));
        if (attempt is null)
        {
            return Task.FromResult(false);
        }

        var effectiveTotal = Math.Max(attempt.TotalChars ?? 0, totalChars);
        attempt.SaveProgress(typedChars, effectiveTotal, timestamp, clientIpAddress);
        return Task.FromResult(true);
    }

    public bool FailNextTrySubmit { get; set; }

    public bool DeleteOnNextTrySubmit { get; set; }

    public Task<bool> TrySubmitIfOpened(
        TypingAttempt attempt,
        CancellationToken cancellationToken = default)
    {
        if (DeleteOnNextTrySubmit)
        {
            DeleteOnNextTrySubmit = false;
            Items.RemoveAll(item => item.Id == attempt.Id);
            return Task.FromResult(false);
        }

        if (FailNextTrySubmit)
        {
            FailNextTrySubmit = false;
            return Task.FromResult(false);
        }

        var index = Items.FindIndex(item => item.Id == attempt.Id);
        if (index < 0 || Items[index].Status != QuizAttemptStatus.Opened)
        {
            return Task.FromResult(false);
        }

        Items[index] = attempt;
        return Task.FromResult(true);
    }

    public Task<bool> TryUpdateFullName(
        Guid id,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        var attempt = Items.FirstOrDefault(item => item.Id == id);
        if (attempt is null)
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
        var attempt = Items.FirstOrDefault(item =>
            item.Id == id
            && item.ClientIpAddress == expectedIpAddress
            && item.ClientHostName != hostName);
        if (attempt is null)
        {
            return Task.FromResult(false);
        }

        attempt.SetClientHostName(hostName);
        return Task.FromResult(true);
    }
}
