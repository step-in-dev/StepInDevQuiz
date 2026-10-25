using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizAttemptService : IQuizAttemptService
{
    private readonly Dictionary<Guid, List<QuizAttemptSummary>> _byQuizId = [];
    private readonly Dictionary<Guid, QuizAttemptDetail> _detailsById = [];
    private readonly Dictionary<string, bool> _collectByCode = new(StringComparer.Ordinal);

    private int _listCallCount;

    /// <summary>
    /// When set, every <see cref="ListByQuizId"/> awaits this task before returning.
    /// </summary>
    public Task? ListDelay { get; set; }

    /// <summary>
    /// When set, quiz-level taking overrides are resolved from the latest saved quiz
    /// (mirrors persisted quiz settings for editor-save tests).
    /// </summary>
    public FakeQuizService? QuizService { get; set; }

    public int ListCallCount => Volatile.Read(ref _listCallCount);

    public void SetCollectStudentInfo(string code, bool collect) =>
        _collectByCode[code] = collect;

    public void Seed(Guid quizId, params QuizAttemptSummary[] summaries) =>
        _byQuizId[quizId] = summaries.ToList();

    public void SeedDetail(Guid attemptId, QuizAttemptDetail detail) =>
        _detailsById[attemptId] = detail;

    public Task<TakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default)
    {
        if (QuizService is not null)
        {
            var content = QuizService.Quizzes.Values.FirstOrDefault(item =>
                string.Equals(item.Code, code, StringComparison.Ordinal));
            if (content is not null && content.OverrideTakingSettings)
            {
                return Task.FromResult(new TakingSettingsResponse(
                    content.CollectStudentInfo,
                    content.TimeLimitMinutes));
            }
        }

        var collect = _collectByCode.GetValueOrDefault(code, true);
        return Task.FromResult(new TakingSettingsResponse(collect));
    }

    public Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public async Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        if (ListDelay is not null)
        {
            await ListDelay.WaitAsync(cancellationToken);
        }

        Interlocked.Increment(ref _listCallCount);

        IReadOnlyList<QuizAttemptSummary> list = _byQuizId.TryGetValue(quizId, out var items)
            ? items
            : [];
        return list;
    }

    public Task<QuizAttemptDetail> GetDetail(
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        if (!_detailsById.TryGetValue(attemptId, out var detail))
        {
            throw new QuizAttemptInvalidException("Попытка не найдена.");
        }

        return Task.FromResult(detail);
    }

    public Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default)
    {
        foreach (var pair in _byQuizId)
        {
            pair.Value.RemoveAll(summary => summary.Id == attemptId);
        }

        _detailsById.Remove(attemptId);
        return Task.CompletedTask;
    }

    public Task DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default)
    {
        if (_byQuizId.TryGetValue(quizId, out var items))
        {
            foreach (var summary in items)
            {
                _detailsById.Remove(summary.Id);
            }

            items.Clear();
        }

        return Task.CompletedTask;
    }

    public static QuizAttemptSummary Summary(
        string fullName,
        DateTimeOffset? openedAt = null) =>
        new(
            Guid.NewGuid(),
            fullName,
            QuizAttemptStatus.Opened,
            openedAt ?? QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null);
}
