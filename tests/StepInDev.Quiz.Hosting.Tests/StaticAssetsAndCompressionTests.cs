using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class StaticAssetsAndCompressionTests
{
    private const string SampleJs = "/* stepindev-player-fixture */ console.log('hello');";
    private const string ImmutableCacheControl = "public, max-age=31536000, immutable";
    private static readonly string[] GzipEncodingHeader = ["gzip"];
    private const string OnePixelPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    [TestCase(true)]
    [TestCase(false)]
    public async Task StaticPlayerAsset_ServesPrecompressedGzipVerbatim_WhenAccepted(bool isReviewHost)
    {
        using var host = CreateHost(isReviewHost);
        var (rawBytes, gzBytes) = WritePlayerFixtures(host.WwwRoot, includeGzip: true);

        using var request = CreateGet("/player.iife.js?v=12345", "gzip");
        using var response = await host.Client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentEncoding, Is.EqualTo(GzipEncodingHeader));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/javascript"));
        Assert.That(response.Headers.Vary, Does.Contain("Accept-Encoding"));
        Assert.That(GetCacheControl(response), Is.EqualTo(ImmutableCacheControl));
        Assert.That(body, Is.EqualTo(gzBytes));
        Assert.That(DecompressGzip(body), Is.EqualTo(rawBytes));
    }

    [TestCase(true, null)]
    [TestCase(true, "br")]
    [TestCase(true, "gzip;q=0, *;q=1")]
    [TestCase(false, null)]
    [TestCase(false, "br")]
    [TestCase(false, "gzip;q=0, *;q=1")]
    public async Task StaticPlayerAsset_FallsBackToUncompressed_WhenGzipNotAccepted(
        bool isReviewHost,
        string? acceptEncoding)
    {
        using var host = CreateHost(isReviewHost);
        var (rawBytes, _) = WritePlayerFixtures(host.WwwRoot, includeGzip: true);

        using var request = CreateGet("/player.iife.js?v=12345", acceptEncoding);
        using var response = await host.Client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/javascript"));
        Assert.That(response.Content.Headers.ContentEncoding, Is.Empty);
        Assert.That(response.Headers.Vary, Does.Contain("Accept-Encoding"));
        Assert.That(GetCacheControl(response), Is.EqualTo(ImmutableCacheControl));
        Assert.That(body, Is.EqualTo(rawBytes));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task StaticPlayerAsset_FallsBackToUncompressed_WhenGzipSidecarMissing(bool isReviewHost)
    {
        using var host = CreateHost(isReviewHost);
        var (rawBytes, _) = WritePlayerFixtures(host.WwwRoot, includeGzip: false);

        using var request = CreateGet("/player.iife.js?v=12345", "gzip");
        using var response = await host.Client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/javascript"));
        Assert.That(response.Content.Headers.ContentEncoding, Is.Empty);
        Assert.That(body, Is.EqualTo(rawBytes));
    }

    [TestCase("/player.iife.js", "no-cache")]
    [TestCase("/player.iife.js?v=0", "no-cache")]
    [TestCase("/player.iife.js?v=638700000000000000", ImmutableCacheControl)]
    public async Task StaticPlayerAsset_SetsCacheControl_BasedOnVersionQuery(string url, string expected)
    {
        using var host = CreateHost(isReviewHost: false);
        WritePlayerFixtures(host.WwwRoot, includeGzip: true);

        using var request = CreateGet(url, "gzip");
        using var response = await host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(GetCacheControl(response), Is.EqualTo(expected));
    }

    [Test]
    public async Task StaticPlayerAsset_SupportsConditionalNotModified_AndHead()
    {
        using var host = CreateHost(isReviewHost: false);
        WritePlayerFixtures(host.WwwRoot, includeGzip: true);

        using var firstRequest = CreateGet("/player.iife.js?v=12345", "gzip");
        using var firstResponse = await host.Client.SendAsync(firstRequest);
        Assert.That(firstResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var etag = firstResponse.Headers.ETag;
        Assert.That(etag, Is.Not.Null);

        using var conditionalRequest = CreateGet("/player.iife.js?v=12345", "gzip");
        conditionalRequest.Headers.IfNoneMatch.Add(etag!);
        using var conditionalResponse = await host.Client.SendAsync(conditionalRequest);
        Assert.That(conditionalResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotModified));
        Assert.That(GetCacheControl(conditionalResponse), Is.EqualTo(ImmutableCacheControl));
        Assert.That(conditionalResponse.Headers.Vary, Does.Contain("Accept-Encoding"));

        using var headRequest = new HttpRequestMessage(HttpMethod.Head, "/player.iife.js?v=12345");
        headRequest.Headers.TryAddWithoutValidation("Accept-Encoding", "gzip");
        using var headResponse = await host.Client.SendAsync(headRequest);
        var headBody = await headResponse.Content.ReadAsByteArrayAsync();
        Assert.That(headResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(headResponse.Content.Headers.ContentEncoding, Is.EqualTo(GzipEncodingHeader));
        Assert.That(headBody, Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task StaticAsset_DirectGzipRequest_ReturnsNotFound(bool isReviewHost)
    {
        using var host = CreateHost(isReviewHost);
        WritePlayerFixtures(host.WwwRoot, includeGzip: true);

        using var response = await host.Client.GetAsync("/player.iife.js.gz");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task StudentHost_CompressesDynamicJsonAndHtml_WhenGzipAccepted()
    {
        using var factory = new StudentHostFactory();
        using var client = factory.CreateClient();
        var (code, _) = await SeedQuizWithImage(factory.Services, practiceMode: true);

        using var jsonGzRequest = CreateGet($"/api/quizzes/{code}", "gzip");
        using var jsonGzResponse = await client.SendAsync(jsonGzRequest);
        var jsonGzBytes = await jsonGzResponse.Content.ReadAsByteArrayAsync();
        Assert.That(jsonGzResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(jsonGzResponse.Content.Headers.ContentEncoding, Is.EqualTo(GzipEncodingHeader));
        var jsonText = Encoding.UTF8.GetString(DecompressGzip(jsonGzBytes));
        Assert.That(jsonText, Does.Contain("Рисунок"));

        using var jsonRawRequest = CreateGet($"/api/quizzes/{code}", acceptEncoding: null);
        using var jsonRawResponse = await client.SendAsync(jsonRawRequest);
        var jsonRawText = await jsonRawResponse.Content.ReadAsStringAsync();
        Assert.That(jsonRawResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(jsonRawResponse.Content.Headers.ContentEncoding, Is.Empty);
        Assert.That(jsonRawText, Does.Contain("Рисунок"));

        using var htmlGzRequest = CreateGet($"/take/{code}", "gzip");
        using var htmlGzResponse = await client.SendAsync(htmlGzRequest);
        var htmlGzBytes = await htmlGzResponse.Content.ReadAsByteArrayAsync();
        Assert.That(htmlGzResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(htmlGzResponse.Content.Headers.ContentEncoding, Is.EqualTo(GzipEncodingHeader));
        Assert.That(Encoding.UTF8.GetString(DecompressGzip(htmlGzBytes)), Does.Contain("stepindev-quiz-session"));
    }

    [Test]
    public async Task ReviewHost_CompressesReportJsonAndHtml_WhenGzipAccepted()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var quizId = await SeedSubmittedQuiz(factory.Services);

        using var reportRequest = CreateGet(
            $"/api/review/quizzes/{quizId}?token={ReviewHostFactory.AccessToken}",
            "gzip");
        using var reportResponse = await client.SendAsync(reportRequest);
        var reportBytes = await reportResponse.Content.ReadAsByteArrayAsync();
        Assert.That(reportResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(reportResponse.Content.Headers.ContentEncoding, Is.EqualTo(GzipEncodingHeader));
        Assert.That(Encoding.UTF8.GetString(DecompressGzip(reportBytes)), Does.Contain("submittedAttempts"));

        using var pageRequest = CreateGet(
            $"/review/{quizId}?token={ReviewHostFactory.AccessToken}",
            "gzip");
        using var pageResponse = await client.SendAsync(pageRequest);
        var pageBytes = await pageResponse.Content.ReadAsByteArrayAsync();
        Assert.That(pageResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(pageResponse.Content.Headers.ContentEncoding, Is.EqualTo(GzipEncodingHeader));
        Assert.That(Encoding.UTF8.GetString(DecompressGzip(pageBytes)), Does.Contain("stepindev-quiz-review"));
    }

    [Test]
    public async Task QuizImages_RemainUncompressed_WhenGzipAccepted()
    {
        using var studentFactory = new StudentHostFactory();
        using var studentClient = studentFactory.CreateClient();
        var (code, imageId) = await SeedQuizWithImage(studentFactory.Services, practiceMode: true);

        using var studentRequest = CreateGet($"/api/quizzes/{code}/images/{imageId}", "gzip");
        using var studentResponse = await studentClient.SendAsync(studentRequest);
        Assert.That(studentResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(studentResponse.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(studentResponse.Content.Headers.ContentEncoding, Is.Empty);

        using var reviewFactory = new ReviewHostFactory();
        using var reviewClient = reviewFactory.CreateClient();
        var (quizId, reviewImageId) = await SeedQuizWithImageById(reviewFactory.Services);

        using var reviewRequest = CreateGet(
            $"/api/review/quizzes/{quizId}/images/{reviewImageId}?token={ReviewHostFactory.AccessToken}",
            "gzip");
        using var reviewResponse = await reviewClient.SendAsync(reviewRequest);
        Assert.That(reviewResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(reviewResponse.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(reviewResponse.Content.Headers.ContentEncoding, Is.Empty);
    }

    private static TestHostHandle CreateHost(bool isReviewHost)
    {
        if (isReviewHost)
        {
            var review = new ReviewHostFactory();
            return new TestHostHandle(review, review.CreateClient(), review.WwwRoot);
        }

        var student = new StudentHostFactory();
        return new TestHostHandle(student, student.CreateClient(), student.WwwRoot);
    }

    private static HttpRequestMessage CreateGet(string url, string? acceptEncoding)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (acceptEncoding is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Encoding", acceptEncoding);
        }

        return request;
    }

    private static (byte[] Raw, byte[] Gzip) WritePlayerFixtures(string wwwroot, bool includeGzip)
    {
        var raw = Encoding.UTF8.GetBytes(SampleJs);
        File.WriteAllBytes(Path.Combine(wwwroot, "player.iife.js"), raw);
        var gzip = CompressGzipLevel9(raw);
        if (includeGzip)
        {
            File.WriteAllBytes(Path.Combine(wwwroot, "player.iife.js.gz"), gzip);
        }

        return (raw, gzip);
    }

    private static byte[] CompressGzipLevel9(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            gzip.Write(data);
        }

        return output.ToArray();
    }

    private static byte[] DecompressGzip(byte[] compressed)
    {
        using var input = new MemoryStream(compressed);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    private static string GetCacheControl(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Cache-Control", out var values)
            ? string.Join(", ", values)
            : string.Empty;

    private static async Task<(string Code, string ImageId)> SeedQuizWithImage(
        IServiceProvider services,
        bool practiceMode)
    {
        var (quizId, imageId) = await SeedQuizWithImageById(services);
        await using var scope = services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var quiz = await quizService.GetById(quizId);
        if (practiceMode)
        {
            await quizService.Save(quiz with { Mode = QuizMode.Practice });
        }

        return (quiz.Code, imageId);
    }

    private static async Task<(Guid QuizId, string ImageId)> SeedQuizWithImageById(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var images = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
        var stored = await images.Store(Convert.FromBase64String(OnePixelPngBase64));
        var quizId = await quizService.Create();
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
                    Guid.NewGuid(),
                    "Что изображено?",
                    QuestionType.OpenText,
                    "точка",
                    [],
                    ImageId: stored.Id)
            ]));
        return (quizId, stored.Id);
    }

    private static async Task<Guid> SeedSubmittedQuiz(IServiceProvider services)
    {
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        Guid quizId;
        await using (var scope = services.CreateAsyncScope())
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
                            new ChoiceContent(Guid.NewGuid(), "5", false)
                        ])
                ]));
        }

        await using (var scope = services.CreateAsyncScope())
        {
            var quizzes = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
            var runs = scope.ServiceProvider.GetRequiredService<IQuizRunRepository>();
            var quiz = await quizzes.GetById(quizId) ?? throw new InvalidOperationException();
            var snapshot = QuizSnapshotBuilder.FromQuiz(quiz);
            var submission = new QuizSubmission([new SubmittedAnswer(questionId, [correctId], null)]);
            var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
            var attempt = QuizAttempt.Open(quizId, "Hidden Student", DateTimeOffset.UtcNow);
            attempt.AssignRun((await runs.EnsureActiveRun(quizId, DateTimeOffset.UtcNow)).Id);
            attempt.Submit(new QuizAttemptProgress(
                1,
                1,
                JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
                JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
                JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
                DateTimeOffset.UtcNow));
            await attempts.Add(attempt);
        }

        return quizId;
    }

    private sealed class TestHostHandle(IDisposable host, HttpClient client, string wwwRoot) : IDisposable
    {
        public HttpClient Client { get; } = client;

        public string WwwRoot { get; } = wwwRoot;

        public void Dispose()
        {
            Client.Dispose();
            host.Dispose();
        }
    }
}
