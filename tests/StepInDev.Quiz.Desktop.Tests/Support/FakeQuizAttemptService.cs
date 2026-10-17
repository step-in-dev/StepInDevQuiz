using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizAttemptService : IQuizAttemptService
{
    private readonly Dictionary<Guid, List<QuizAttemptSummary>> _byQuizId = [];
    private readonly Dictionary<string, bool> _collectByCode = new(StringComparer.Ordinal);

    private int _listCallCount;

    /// <summary>
    /// When set, every <see cref="ListByQuizId"/> awaits this task before returning.
    /// </summary>
    public Task? ListDelay { get; set; }

    public int ListCallCount => Volatile.Read(ref _listCallCount);

    public void SetCollectStudentInfo(string code, bool collect) =>
        _collectByCode[code] = collect;

    public void Seed(Guid quizId, params QuizAttemptSummary[] summaries) =>
        _byQuizId[quizId] = summaries.ToList();

    public Task<TakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default)
    {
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

    public static QuizAttemptSummary Summary(
        string fullName,
        DateTimeOffset? openedAt = null) =>
        new(
            Guid.NewGuid(),
            fullName,
            QuizAttemptStatus.Opened,
            openedAt ?? QuizDraftFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null,
            AnswersJson: null,
            GradeJson: null,
            QuizSnapshotJson: null);
}
