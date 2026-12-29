using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class ReviewHostRunTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private const string TokenQuery = "?token=" + ReviewHostFactory.AccessToken;

    [Test]
    public async Task GetRunReport_ReturnsOnlyThatRunAttempts()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var seeded = await SeedTwoRunsAsync(factory);

        var runBody = await client.GetStringAsync(
            $"/api/review/quizzes/{seeded.QuizId}/runs/{seeded.FirstRunId}{TokenQuery}");
        var runReport = JsonSerializer.Deserialize<QuizAnalyticsReport>(runBody, JsonOptions);
        Assert.That(runReport, Is.Not.Null);
        Assert.That(runReport!.SubmittedAttempts, Is.EqualTo(1));
        Assert.That(runReport.Questions[0].CorrectCount, Is.EqualTo(1));

        var allBody = await client.GetStringAsync($"/api/review/quizzes/{seeded.QuizId}{TokenQuery}");
        var allReport = JsonSerializer.Deserialize<QuizAnalyticsReport>(allBody, JsonOptions);
        Assert.That(allReport!.SubmittedAttempts, Is.EqualTo(2));
    }

    [Test]
    public async Task GetRunReport_RequiresToken()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var seeded = await SeedTwoRunsAsync(factory);

        var response = await client.GetAsync(
            $"/api/review/quizzes/{seeded.QuizId}/runs/{seeded.FirstRunId}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetReviewPage_WithRun_EmbedsRunScopedReportSource()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var seeded = await SeedTwoRunsAsync(factory);

        var response = await client.GetAsync(
            $"/review/{seeded.QuizId}{TokenQuery}&run={seeded.SecondRunId:D}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain(
            $"/api/review/quizzes/{seeded.QuizId}/runs/{seeded.SecondRunId}"));
    }

    [Test]
    public async Task GetRunImage_ServesReferencedQuestionImage()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var (quizId, runId, imageId) = await SeedQuizWithImageAndRunAsync(factory);

        var response = await client.GetAsync(
            $"/api/review/quizzes/{quizId}/runs/{runId}/images/{imageId}{TokenQuery}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
    }

    private sealed record SeededRuns(Guid QuizId, Guid FirstRunId, Guid SecondRunId);

    private static async Task<SeededRuns> SeedTwoRunsAsync(ReviewHostFactory factory)
    {
        var seeded = await HostingQuizSeed.ArithmeticQuizAsync(factory.Services);
        await using var scope = factory.Services.CreateAsyncScope();
        var quizzes = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
        var runs = scope.ServiceProvider.GetRequiredService<IQuizRunRepository>();
        var quiz = await quizzes.GetById(seeded.QuizId) ?? throw new InvalidOperationException();
        var snapshot = QuizSnapshotBuilder.FromQuiz(quiz);
        var now = DateTimeOffset.UtcNow;

        var firstRunId = (await runs.EnsureActiveRun(seeded.QuizId, now)).Id;
        await HostingQuizSeed.AddSubmittedAttemptAsync(
            attempts,
            new HostingQuizSeed.SeededSubmittedAttempt(
                seeded.QuizId,
                firstRunId,
                now,
                snapshot,
                new QuizSubmission([new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)]),
                new QuizGrade(1, 1, [new QuestionGrade(seeded.QuestionId, true)])));

        var secondRunId = (await runs.StartNewRun(seeded.QuizId, "5 «Б»", now.AddMinutes(1))).Id;
        await HostingQuizSeed.AddSubmittedAttemptAsync(
            attempts,
            new HostingQuizSeed.SeededSubmittedAttempt(
                seeded.QuizId,
                secondRunId,
                now.AddMinutes(1),
                snapshot,
                new QuizSubmission([new SubmittedAnswer(seeded.QuestionId, [seeded.WrongId], null)]),
                new QuizGrade(0, 1, [new QuestionGrade(seeded.QuestionId, false)])));

        return new SeededRuns(seeded.QuizId, firstRunId, secondRunId);
    }

    private static async Task<(Guid QuizId, Guid RunId, string ImageId)> SeedQuizWithImageAndRunAsync(
        ReviewHostFactory factory)
    {
        var seeded = await HostingQuizSeed.QuizWithImageAsync(factory.Services);
        await using var scope = factory.Services.CreateAsyncScope();
        var quizzes = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
        var runs = scope.ServiceProvider.GetRequiredService<IQuizRunRepository>();
        var quiz = await quizzes.GetById(seeded.QuizId) ?? throw new InvalidOperationException();
        var snapshot = QuizSnapshotBuilder.FromQuiz(quiz);
        var now = DateTimeOffset.UtcNow;
        var runId = (await runs.EnsureActiveRun(seeded.QuizId, now)).Id;
        await HostingQuizSeed.AddSubmittedAttemptAsync(
            attempts,
            new HostingQuizSeed.SeededSubmittedAttempt(
                seeded.QuizId,
                runId,
                now,
                snapshot,
                new QuizSubmission([new SubmittedAnswer(seeded.QuestionId, null, "точка")]),
                new QuizGrade(1, 1, [new QuestionGrade(seeded.QuestionId, true)]),
                FullName: "Ann"));

        return (seeded.QuizId, runId, seeded.ImageId);
    }
}
