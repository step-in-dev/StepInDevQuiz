using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeQuizAttemptService : IQuizAttemptService
{
    private readonly Dictionary<Guid, List<QuizAttemptSummary>> _byQuizId = [];
    private readonly Dictionary<Guid, QuizAttemptDetail> _detailsById = [];
    private readonly Dictionary<string, QuizMode> _modeByCode = new(StringComparer.Ordinal);

    private int _listCallCount;
    private int _detailCallCount;

    /// <summary>
    /// When set, every <see cref="ListByQuizId"/> awaits this task before returning.
    /// </summary>
    public Task? ListDelay { get; set; }

    /// <summary>
    /// When set, every <see cref="GetDetail"/> awaits this task before returning.
    /// </summary>
    public Task? DetailDelay { get; set; }

    /// <summary>
    /// When set, taking settings are resolved from the latest saved quiz in this service.
    /// </summary>
    public FakeQuizService? QuizService { get; set; }

    public int ListCallCount => Volatile.Read(ref _listCallCount);

    public int DetailCallCount => Volatile.Read(ref _detailCallCount);

    public void SetQuizMode(string code, QuizMode mode) => _modeByCode[code] = mode;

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
            if (content is not null)
            {
                return Task.FromResult(ToResponse(content));
            }
        }

        var mode = _modeByCode.GetValueOrDefault(code, QuizMode.Control);
        return Task.FromResult(ToResponse(mode, QuizLimits.DefaultTimeLimitMinutes));
    }

    public Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public List<Guid?> ListRunIdHistory { get; } = [];

    public async Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        if (ListDelay is not null)
        {
            await ListDelay.WaitAsync(cancellationToken);
        }

        Interlocked.Increment(ref _listCallCount);
        ListRunIdHistory.Add(runId);

        IReadOnlyList<QuizAttemptSummary> list = _byQuizId.TryGetValue(quizId, out var items)
            ? items
            : [];
        return runId is Guid run
            ? list.Where(summary => summary.RunId == run).ToList()
            : list;
    }

    public async Task<QuizAttemptDetail> GetDetail(
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _detailCallCount);
        if (DetailDelay is not null)
        {
            await DetailDelay.WaitAsync(cancellationToken);
        }

        if (!_detailsById.TryGetValue(attemptId, out var detail))
        {
            throw new QuizAttemptInvalidException("Попытка не найдена.");
        }

        return detail;
    }

    public Exception? DeleteAttemptException { get; set; }

    public Exception? DeleteByQuizIdException { get; set; }

    public Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default)
    {
        if (DeleteAttemptException is not null)
        {
            return Task.FromException(DeleteAttemptException);
        }

        foreach (var pair in _byQuizId)
        {
            pair.Value.RemoveAll(summary => summary.Id == attemptId);
        }

        _detailsById.Remove(attemptId);
        return Task.CompletedTask;
    }

    public List<(Guid AttemptId, string FullName)> RenameCalls { get; } = [];

    public Exception? RenameException { get; set; }

    public Task RenameAttempt(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        RenameCalls.Add((attemptId, fullName));
        if (RenameException is not null)
        {
            return Task.FromException(RenameException);
        }

        foreach (var items in _byQuizId.Values)
        {
            var index = items.FindIndex(summary => summary.Id == attemptId);
            if (index >= 0)
            {
                items[index] = items[index] with { FullName = fullName.Trim() };
                return Task.CompletedTask;
            }
        }

        return Task.FromException(new QuizAttemptInvalidException("Попытка не найдена."));
    }

    public List<IReadOnlyList<Guid>> DeleteBatchCalls { get; } = [];

    public Task<int> DeleteAttempts(
        IReadOnlyList<Guid> attemptIds,
        CancellationToken cancellationToken = default)
    {
        var copy = attemptIds.Distinct().ToList();
        DeleteBatchCalls.Add(copy.ToList());
        var deleted = copy.Count(RemoveAttempt);
        return Task.FromResult(deleted);
    }

    public bool RemoveAttempt(Guid attemptId)
    {
        var removed = false;
        foreach (var items in _byQuizId.Values)
        {
            removed |= items.RemoveAll(summary => summary.Id == attemptId) > 0;
        }

        _detailsById.Remove(attemptId);
        return removed;
    }

    public int MoveSummaries(IReadOnlyList<Guid> attemptIds, Guid targetRunId)
    {
        var moved = 0;
        foreach (var items in _byQuizId.Values)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (attemptIds.Contains(items[i].Id) && items[i].RunId != targetRunId)
                {
                    items[i] = items[i] with { RunId = targetRunId };
                    moved++;
                }
            }
        }

        return moved;
    }

    public Guid? FindQuizId(Guid attemptId)
    {
        foreach (var (quizId, items) in _byQuizId)
        {
            if (items.Any(summary => summary.Id == attemptId))
            {
                return quizId;
            }
        }

        return null;
    }

    public Task DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default)
    {
        if (DeleteByQuizIdException is not null)
        {
            return Task.FromException(DeleteByQuizIdException);
        }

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

    public List<(Guid AttemptId, Guid QuestionId, int? EarnedPoints)> OverrideCalls { get; } = [];

    public List<(Guid QuizId, Guid QuestionId, string Answer)> AcceptKeyCalls { get; } = [];

    public QuizAttemptRegradeResult OverrideResult { get; set; } = new(0, 0, 0);

    public AcceptOpenTextKeyResult AcceptKeyResult { get; set; } = new(false, null, 0);

    public Task<QuizAttemptRegradeResult> OverrideQuestionGrade(
        Guid attemptId,
        Guid questionId,
        int? earnedPoints,
        CancellationToken cancellationToken = default)
    {
        OverrideCalls.Add((attemptId, questionId, earnedPoints));
        return Task.FromResult(OverrideResult);
    }

    public Task<AcceptOpenTextKeyResult> AcceptOpenTextAnswerForQuiz(
        Guid quizId,
        Guid questionId,
        string answerText,
        CancellationToken cancellationToken = default)
    {
        AcceptKeyCalls.Add((quizId, questionId, answerText));
        return Task.FromResult(AcceptKeyResult);
    }

    private static TakingSettingsResponse ToResponse(QuizContent content)
    {
        var practice = content.Mode == QuizMode.Practice;
        return new TakingSettingsResponse(
            CollectStudentInfo: !practice,
            TimeLimitMinutes: practice ? null : content.TimeLimitMinutes,
            Practice: practice);
    }

    private static TakingSettingsResponse ToResponse(QuizMode mode, int timeLimitMinutes)
    {
        var practice = mode == QuizMode.Practice;
        return new TakingSettingsResponse(
            CollectStudentInfo: !practice,
            TimeLimitMinutes: practice ? null : timeLimitMinutes,
            Practice: practice);
    }

    public static QuizAttemptSummary Summary(
        string fullName,
        DateTimeOffset? openedAt = null,
        Guid runId = default) =>
        new(
            Guid.NewGuid(),
            fullName,
            QuizAttemptStatus.Opened,
            openedAt ?? QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null,
            null,
            null,
            null,
            null,
            null,
            runId);
}
