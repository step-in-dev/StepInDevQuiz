using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizAttemptService : IQuizAttemptService
{
    private readonly Dictionary<Guid, List<QuizAttemptSummary>> _byQuizId = [];
    private readonly Dictionary<string, bool> _collectByCode = new(StringComparer.Ordinal);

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

    public Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizAttemptSummary> list = _byQuizId.TryGetValue(quizId, out var items)
            ? items
            : [];
        return Task.FromResult(list);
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
