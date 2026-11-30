using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizAnalyticsService : IQuizAnalyticsService
{
    private readonly Dictionary<Guid, QuizAnalyticsReport> _reports = [];
    private int _getReportCount;

    public int GetReportCount => Volatile.Read(ref _getReportCount);

    public void Seed(Guid quizId, QuizAnalyticsReport report) => _reports[quizId] = report;

    public Task<QuizAnalyticsReport> GetReport(Guid quizId, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _getReportCount);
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
