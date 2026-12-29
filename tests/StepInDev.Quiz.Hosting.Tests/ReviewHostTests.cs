using System.Net;
using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class ReviewHostTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    [Test]
    public async Task GetReport_RequiresTokenAndLoopback()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var quizId = await SeedSubmittedQuiz(factory);

        var missing = await client.GetAsync($"/api/review/quizzes/{quizId}");
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        var wrong = await client.GetAsync($"/api/review/quizzes/{quizId}?token=nope");
        Assert.That(wrong.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/review/quizzes/{quizId}");
        request.Headers.Add("X-Review-Token", ReviewHostFactory.AccessToken);
        var ok = await client.SendAsync(request);
        Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(ok.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(ok.Headers.CacheControl?.NoCache, Is.True);
    }

    [Test]
    public async Task GetReport_RejectsNonLoopbackEvenWithToken()
    {
        using var factory = new ReviewHostFactory(IPAddress.Parse("8.8.8.8"));
        using var client = factory.CreateClient();
        var quizId = await SeedSubmittedQuiz(factory);

        var response = await client.GetAsync(
            $"/api/review/quizzes/{quizId}?token={ReviewHostFactory.AccessToken}");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetReport_OmitsPiiFields()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var quizId = await SeedSubmittedQuiz(factory, fullName: "Иванов Иван");

        var body = await client.GetStringAsync(
            $"/api/review/quizzes/{quizId}?token={ReviewHostFactory.AccessToken}");
        Assert.That(body, Does.Not.Contain("Иванов"));
        Assert.That(body, Does.Not.Contain("fullName"));
        Assert.That(body, Does.Not.Contain("clientIp"));
        Assert.That(body, Does.Not.Contain("focusLoss"));

        var report = JsonSerializer.Deserialize<QuizAnalyticsReport>(body, JsonOptions);
        Assert.That(report, Is.Not.Null);
        Assert.That(report!.SubmittedAttempts, Is.EqualTo(1));
        Assert.That(report.Questions, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Create_BindsLoopbackEphemeralPort()
    {
        var host = ReviewWebHost.Create([], ReviewHostFactory.AccessToken);
        try
        {
            await host.StartAsync();
            var addresses = QuizWebHost.GetListenAddresses(host);
            Assert.That(addresses, Is.Not.Empty);
            Assert.That(addresses.All(address => new Uri(address).Host == "127.0.0.1"), Is.True);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    [Test]
    public async Task GetReviewPage_EmbedsCustomElement()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var quizId = Guid.NewGuid();

        var response = await client.GetAsync(
            $"/review/{quizId}?token={ReviewHostFactory.AccessToken}&question={Guid.NewGuid():D}&sort=hardest");
        var html = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain("stepindev-quiz-review"));
        Assert.That(html, Does.Contain(quizId.ToString("D")));
        Assert.That(html, Does.Contain("sort=\"hardest\""));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
    }

    [Test]
    public async Task GetImage_ServesReferencedQuestionImage()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var (quizId, imageId) = await SeedQuizWithImage(factory);

        var response = await client.GetAsync(
            $"/api/review/quizzes/{quizId}/images/{imageId}?token={ReviewHostFactory.AccessToken}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(response.Headers.CacheControl?.Private, Is.True);
        Assert.That(response.Headers.CacheControl?.MaxAge, Is.EqualTo(TimeSpan.FromSeconds(31536000)));
    }

    [Test]
    public async Task GetImage_RequiresToken()
    {
        using var factory = new ReviewHostFactory();
        using var client = factory.CreateClient();
        var (quizId, imageId) = await SeedQuizWithImage(factory);

        var response = await client.GetAsync($"/api/review/quizzes/{quizId}/images/{imageId}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task StudentHost_DoesNotExposeReviewRoutes()
    {
        using var factory = new StudentHostFactory();
        using var client = factory.CreateClient();
        var quizId = Guid.NewGuid();

        var page = await client.GetAsync($"/review/{quizId}?token=anything");
        var api = await client.GetAsync($"/api/review/quizzes/{quizId}?token=anything");

        Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(api.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    private static Task<Guid> SeedSubmittedQuiz(ReviewHostFactory factory, string fullName = "Hidden Student") =>
        HostingQuizSeed.SubmittedQuizAsync(factory.Services, fullName);

    private static async Task<(Guid QuizId, string ImageId)> SeedQuizWithImage(ReviewHostFactory factory)
    {
        var seeded = await HostingQuizSeed.QuizWithImageAsync(factory.Services);
        return (seeded.QuizId, seeded.ImageId);
    }
}
