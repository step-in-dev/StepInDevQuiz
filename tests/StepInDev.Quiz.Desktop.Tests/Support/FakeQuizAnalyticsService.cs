using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizAnalyticsService : IQuizAnalyticsService
{
    private readonly Dictionary<Guid, QuizAnalyticsReport> _reports = [];
    private int _getReportCount;

    public int GetReportCount => Volatile.Read(ref _getReportCount);

    public List<Guid?> GetReportRunIdHistory { get; } = [];

    public void Seed(Guid quizId, QuizAnalyticsReport report) => _reports[quizId] = report;

    public void Seed(Guid quizId, Guid? runId, QuizAnalyticsReport report) =>
        _reportsByRun[(quizId, runId)] = report;

    private readonly Dictionary<(Guid QuizId, Guid? RunId), QuizAnalyticsReport> _reportsByRun = [];

    public Task<QuizAnalyticsReport> GetReport(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _getReportCount);
        GetReportRunIdHistory.Add(runId);
        if (_reportsByRun.TryGetValue((quizId, runId), out var runReport))
        {
            return Task.FromResult(runReport);
        }

        if (!_reports.TryGetValue(quizId, out var report))
        {
            throw new QuizNotFoundException(quizId);
        }

        return Task.FromResult(report);
    }

    public Task<QuizImageData> GetImage(
        Guid quizId,
        string imageId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
