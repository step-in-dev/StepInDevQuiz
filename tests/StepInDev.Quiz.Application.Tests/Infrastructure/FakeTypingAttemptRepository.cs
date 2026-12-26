using StepInDev.Quiz.Application.Abstractions;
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

    public Task<TypingAttempt?> GetById(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(item => item.Id == id));

    public Task<IReadOnlyList<TypingAttemptListRow>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TypingAttemptListRow> rows = Items
            .Where(item => item.TypingTextId == typingTextId && (runId is null || item.RunId == runId))
            .OrderByDescending(item => item.OpenedAt)
            .Select(item => new TypingAttemptListRow(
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

    public Task SaveChanges(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        int typedChars,
        int totalChars,
        DateTimeOffset timestamp,
        string? clientIpAddress,
        CancellationToken cancellationToken = default)
    {
        var attempt = Items.FirstOrDefault(item => item.Id == id && item.Status == QuizAttemptStatus.Opened);
        if (attempt is null)
        {
            return Task.FromResult(false);
        }

        attempt.SaveProgress(typedChars, totalChars, timestamp, clientIpAddress);
        return Task.FromResult(true);
    }

    public bool FailNextTrySubmit { get; set; }

    public Task<bool> TrySubmitIfOpened(
        TypingAttempt attempt,
        CancellationToken cancellationToken = default)
    {
        if (FailNextTrySubmit)
        {
            FailNextTrySubmit = false;
            return Task.FromResult(false);
        }

        return Task.FromResult(Items.Any(item => item.Id == attempt.Id && item.Status == QuizAttemptStatus.Submitted));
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
