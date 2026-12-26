using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeTypingAttemptService : ITypingAttemptService
{
    private readonly FakeTypingTextService _texts;

    public FakeTypingAttemptService(FakeTypingTextService texts)
    {
        _texts = texts;
    }

    public List<TypingAttemptSummary> Items { get; } = [];

    public int RenameCallCount { get; private set; }

    public int DeleteCallCount { get; private set; }

    public int DeleteManyCallCount { get; private set; }

    public int DeleteByTextCallCount { get; private set; }

    public Exception? NextTakingSettingsError { get; set; }

    public Exception? DeleteAttemptException { get; set; }

    public Task<TypingTakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default)
    {
        if (NextTakingSettingsError is { } error)
        {
            NextTakingSettingsError = null;
            return Task.FromException<TypingTakingSettingsResponse>(error);
        }

        var text = _texts.Items.Values.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
        if (text is null)
        {
            return Task.FromResult(new TypingTakingSettingsResponse(Practice: true));
        }

        return Task.FromResult(new TypingTakingSettingsResponse(Practice: text.Mode == TypingMode.Practice));
    }

    public Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task SaveProgress(
        string code,
        TypingProgressRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<TypingSubmitResponse> Submit(
        string code,
        TypingSubmitRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TypingAttemptSummary> result = Items
            .Where(item => runId is null || item.RunId == runId)
            .OrderByDescending(item => item.OpenedAt)
            .ToList();
        return Task.FromResult(result);
    }

    public Task RenameAttempt(Guid attemptId, string fullName, CancellationToken cancellationToken = default)
    {
        RenameCallCount++;
        var index = Items.FindIndex(item => item.Id == attemptId);
        if (index >= 0)
        {
            Items[index] = Items[index] with { FullName = fullName.Trim() };
        }

        return Task.CompletedTask;
    }

    public Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default)
    {
        if (DeleteAttemptException is not null)
        {
            return Task.FromException(DeleteAttemptException);
        }

        DeleteCallCount++;
        Items.RemoveAll(item => item.Id == attemptId);
        return Task.CompletedTask;
    }

    public Task<int> DeleteAttempts(IReadOnlyList<Guid> attemptIds, CancellationToken cancellationToken = default)
    {
        DeleteManyCallCount++;
        var idSet = attemptIds.ToHashSet();
        return Task.FromResult(Items.RemoveAll(item => idSet.Contains(item.Id)));
    }

    public Task DeleteByTextId(Guid typingTextId, CancellationToken cancellationToken = default)
    {
        DeleteByTextCallCount++;
        Items.Clear();
        return Task.CompletedTask;
    }
}
