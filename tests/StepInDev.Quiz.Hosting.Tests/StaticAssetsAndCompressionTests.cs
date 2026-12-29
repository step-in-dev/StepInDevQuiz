using System.IO.Compression;
using System.Net;
using System.Text;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class StaticAssetsAndCompressionTests
{
    private const string SampleJs = "/* stepindev-player-fixture */ console.log('hello');";
    private const string ImmutableCacheControl = "public, max-age=31536000, immutable";
    private static readonly string[] GzipEncodingHeader = ["gzip"];

    [TestCase(true, "gzip")]
    [TestCase(true, "gzip, deflate")]
    [TestCase(true, "br, gzip")]
    [TestCase(true, "*")]
    [TestCase(false, "gzip")]
    [TestCase(false, "gzip, deflate")]
    [TestCase(false, "br, gzip")]
    [TestCase(false, "*")]
    public async Task StaticPlayerAsset_ServesPrecompressedGzipVerbatim_WhenAccepted(
        bool isReviewHost,
        string acceptEncoding)
    {
        using var host = CreateHost(isReviewHost);
        var (rawBytes, gzBytes) = WritePlayerFixtures(host.WwwRoot, includeGzip: true);

        using var request = CreateGet("/player.iife.js?v=12345", acceptEncoding);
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
    [TestCase(true, "*;q=1, gzip;q=0")]
    [TestCase(false, null)]
    [TestCase(false, "br")]
    [TestCase(false, "gzip;q=0, *;q=1")]
    [TestCase(false, "*;q=1, gzip;q=0")]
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
    [TestCase("/player.iife.js?v=%200%20", "no-cache")]
    [TestCase("/player.iife.js?v=0&v=0", "no-cache")]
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
        var seeded = await HostingQuizSeed.QuizWithImageAsync(factory.Services, QuizMode.Practice);

        var jsonText = await GetGzipStringAsync(client, $"/api/quizzes/{seeded.Code}");
        Assert.That(jsonText, Does.Contain("Рисунок"));

        using var jsonRawRequest = CreateGet($"/api/quizzes/{seeded.Code}", acceptEncoding: null);
        using var jsonRawResponse = await client.SendAsync(jsonRawRequest);
        var jsonRawText = await jsonRawResponse.Content.ReadAsStringAsync();
        Assert.That(jsonRawResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(jsonRawResponse.Content.Headers.ContentEncoding, Is.Empty);
        Assert.That(jsonRawText, Does.Contain("Рисунок"));

        var htmlText = await GetGzipStringAsync(client, $"/take/{seeded.Code}");
        Assert.That(htmlText, Does.Contain("stepindev-quiz-session"));
    }

    [Test]
    public async Task ReviewHost_CompressesReportJsonAndHtml_WhenGzipAccepted()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var quizId = await HostingQuizSeed.SubmittedQuizAsync(factory.Services);

        var reportText = await GetGzipStringAsync(
            client,
            $"/api/review/quizzes/{quizId}?token={ReviewHostFactory.AccessToken}");
        Assert.That(reportText, Does.Contain("submittedAttempts"));

        var pageText = await GetGzipStringAsync(
            client,
            $"/review/{quizId}?token={ReviewHostFactory.AccessToken}");
        Assert.That(pageText, Does.Contain("stepindev-quiz-review"));
    }

    [Test]
    public async Task QuizImages_RemainUncompressed_WhenGzipAccepted()
    {
        using var studentFactory = new StudentHostFactory();
        using var studentClient = studentFactory.CreateClient();
        var studentSeed = await HostingQuizSeed.QuizWithImageAsync(studentFactory.Services, QuizMode.Practice);

        using var studentRequest = CreateGet($"/api/quizzes/{studentSeed.Code}/images/{studentSeed.ImageId}", "gzip");
        using var studentResponse = await studentClient.SendAsync(studentRequest);
        Assert.That(studentResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(studentResponse.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(studentResponse.Content.Headers.ContentEncoding, Is.Empty);

        using var reviewFactory = new ReviewHostFactory();
        using var reviewClient = reviewFactory.CreateClient();
        var reviewSeed = await HostingQuizSeed.QuizWithImageAsync(reviewFactory.Services);

        using var reviewRequest = CreateGet(
            $"/api/review/quizzes/{reviewSeed.QuizId}/images/{reviewSeed.ImageId}?token={ReviewHostFactory.AccessToken}",
            "gzip");
        using var reviewResponse = await reviewClient.SendAsync(reviewRequest);
        Assert.That(reviewResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(reviewResponse.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(reviewResponse.Content.Headers.ContentEncoding, Is.Empty);
    }

    private static async Task<string> GetGzipStringAsync(HttpClient client, string url)
    {
        using var request = CreateGet(url, "gzip");
        using var response = await client.SendAsync(request);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentEncoding, Is.EqualTo(GzipEncodingHeader));
        return Encoding.UTF8.GetString(DecompressGzip(bytes));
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
