using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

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
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        Guid quizId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
            quizId = await quizService.Create();
            var existing = await quizService.GetById(quizId);
            var now = DateTimeOffset.UtcNow;
            await quizService.Save(new QuizContent(
                quizId,
                "Арифметика",
                existing.Code,
                now,
                now,
                [
                    new QuestionContent(
                        questionId,
                        "2 + 2?",
                        QuestionType.SingleChoice,
                        string.Empty,
                        [
                            new ChoiceContent(correctId, "4", true),
                            new ChoiceContent(wrongId, "5", false)
                        ])
                ]));
        }

        Guid firstRunId;
        Guid secondRunId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var quizzes = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
            var runs = scope.ServiceProvider.GetRequiredService<IQuizRunRepository>();
            var quiz = await quizzes.GetById(quizId) ?? throw new InvalidOperationException();
            var snapshot = QuizSnapshotBuilder.FromQuiz(quiz);
            var now = DateTimeOffset.UtcNow;

            firstRunId = (await runs.EnsureActiveRun(quizId, now)).Id;
            await AddSubmittedAsync(
                attempts, quizId, firstRunId, now, snapshot,
                new QuizSubmission([new SubmittedAnswer(questionId, [correctId], null)]),
                new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]));

            secondRunId = (await runs.StartNewRun(quizId, "5 «Б»", now.AddMinutes(1))).Id;
            await AddSubmittedAsync(
                attempts, quizId, secondRunId, now.AddMinutes(1), snapshot,
                new QuizSubmission([new SubmittedAnswer(questionId, [wrongId], null)]),
                new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]));
        }

        return new SeededRuns(quizId, firstRunId, secondRunId);
    }

    private static async Task<(Guid QuizId, Guid RunId, string ImageId)> SeedQuizWithImageAndRunAsync(
        ReviewHostFactory factory)
    {
        var questionId = Guid.NewGuid();
        Guid quizId;
        string imageId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
            var images = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
            var stored = await images.Store(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
            imageId = stored.Id;
            quizId = await quizService.Create();
            var existing = await quizService.GetById(quizId);
            var now = DateTimeOffset.UtcNow;
            await quizService.Save(new QuizContent(
                quizId,
                "Рисунок",
                existing.Code,
                now,
                now,
                [
                    new QuestionContent(
                        questionId,
                        "Что изображено?",
                        QuestionType.OpenText,
                        "точка",
                        [],
                        ImageId: imageId)
                ]));
        }

        Guid runId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var quizzes = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
            var runs = scope.ServiceProvider.GetRequiredService<IQuizRunRepository>();
            var quiz = await quizzes.GetById(quizId) ?? throw new InvalidOperationException();
            var snapshot = QuizSnapshotBuilder.FromQuiz(quiz);
            var now = DateTimeOffset.UtcNow;
            runId = (await runs.EnsureActiveRun(quizId, now)).Id;
            var attempt = QuizAttempt.Open(quizId, "Ann", now);
            attempt.AssignRun(runId);
            var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "точка")]);
            var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
            attempt.Submit(new QuizAttemptProgress(
                1,
                1,
                JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
                JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
                JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
                now));
            await attempts.Add(attempt);
        }

        return (quizId, runId, imageId);
    }

    private static async Task AddSubmittedAsync(
        IQuizAttemptRepository attempts,
        Guid quizId,
        Guid runId,
        DateTimeOffset at,
        QuizSnapshot snapshot,
        QuizSubmission submission,
        QuizGrade grade)
    {
        var attempt = QuizAttempt.Open(quizId, "Student", at);
        attempt.AssignRun(runId);
        attempt.Submit(new QuizAttemptProgress(
            grade.Correct,
            1,
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            at.AddSeconds(30)));
        await attempts.Add(attempt);
    }
}
