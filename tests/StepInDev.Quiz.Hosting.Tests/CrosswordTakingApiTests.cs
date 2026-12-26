using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class CrosswordTakingApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private StudentHostFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new StudentHostFactory();
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Join_CrosswordCode_RedirectsToTake()
    {
        var seeded = await SeedCatCrossword();
        using var client = _factory.CreateClient();

        var response = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", seeded.Code)]));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo($"/take/{seeded.Code}"));
    }

    [Test]
    public async Task Join_UnknownCode_ShowsAssignmentNotFound()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", "ZZZZZZ")]));
        var body = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Does.Contain("Задание с таким кодом не найдено."));
        Assert.That(body, Does.Contain("Введите код, который дал учитель."));
        Assert.That(body, Does.Contain(">Код<"));
    }

    [Test]
    public async Task TakePage_CrosswordCode_HostsCrosswordElement()
    {
        var seeded = await SeedCatCrossword();

        var response = await _client.GetAsync($"/take/{seeded.Code}");
        var take = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(take, Does.Contain("stepindev-crossword"));
        Assert.That(take, Does.Contain($"""src="/api/crosswords/{seeded.Code}"""));
        Assert.That(take, Does.Contain("/player.iife.js"));
        Assert.That(take, Does.Contain("/page-chrome.css"));
        Assert.That(take, Does.Not.Contain("stepindev-quiz-session"));
    }

    [Test]
    public async Task Join_QuizAndCrossword_DispatchByOwnCodes()
    {
        var crossword = await SeedCatCrossword();
        await using var scope = _factory.Services.CreateAsyncScope();
        var quizzes = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var quizId = await quizzes.Create();
        var quiz = await quizzes.GetById(quizId);
        Assert.That(quiz.Code, Is.Not.EqualTo(crossword.Code));

        using var client = _factory.CreateClient();
        var quizJoin = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", quiz.Code)]));
        Assert.That(quizJoin.Headers.Location?.ToString(), Is.EqualTo($"/take/{quiz.Code}"));
        var quizTake = await client.GetAsync($"/take/{quiz.Code}");
        Assert.That(await quizTake.Content.ReadAsStringAsync(), Does.Contain("stepindev-quiz-session"));

        var crosswordJoin = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", crossword.Code)]));
        Assert.That(crosswordJoin.Headers.Location?.ToString(), Is.EqualTo($"/take/{crossword.Code}"));
        var crosswordTake = await client.GetAsync($"/take/{crossword.Code}");
        Assert.That(await crosswordTake.Content.ReadAsStringAsync(), Does.Contain("stepindev-crossword"));
    }

    [Test]
    public async Task TakePage_UnknownCode_ShowsAssignmentNotFound()
    {
        var response = await _client.GetAsync("/take/ZZZZZZ");
        var body = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Does.Contain("Задание с таким кодом не найдено."));
        Assert.That(body, Does.Contain("action=\"/join\""));
    }

    [Test]
    public async Task GetStudentCrossword_ReturnsPlacements()
    {
        var seeded = await SeedCatCrossword();

        var response = await _client.GetAsync($"/api/crosswords/{seeded.Code}");
        var document = await response.Content.ReadFromJsonAsync<StudentCrosswordDocument>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(document, Is.Not.Null);
        Assert.That(document!.Title, Is.EqualTo("Информатика"));
        Assert.That(document.Across, Has.Count.EqualTo(1));
        Assert.That(document.Across[0].Answer, Is.EqualTo("КОТ"));
        Assert.That(document.Down, Has.Count.EqualTo(1));
        Assert.That(document.Down[0].Answer, Is.EqualTo("ТОК"));
    }

    [Test]
    public async Task GetStudentCrossword_UnknownCode_Returns404()
    {
        var response = await _client.GetAsync("/api/crosswords/ZZZZZZ");
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        using var json = JsonDocument.Parse(body);
        Assert.That(
            json.RootElement.GetProperty("error").GetString(),
            Is.EqualTo("Кроссворд с кодом «ZZZZZZ» не найден."));
    }

    [Test]
    public async Task BuiltInCrosswordCode_JoinTakeAndApiWorkEndToEnd()
    {
        var builtIn = _factory.Services.GetRequiredService<IBuiltInCrosswords>().All[0];

        var join = await _client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", builtIn.Code)]));
        Assert.That(join.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(join.Headers.Location?.ToString(), Is.EqualTo($"/take/{builtIn.Code}"));

        var take = await _client.GetAsync($"/take/{builtIn.Code}");
        var html = await take.Content.ReadAsStringAsync();
        Assert.That(take.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain("stepindev-crossword"));
        Assert.That(html, Does.Contain($"""src="/api/crosswords/{builtIn.Code}"""));

        var api = await _client.GetAsync($"/api/crosswords/{builtIn.Code}");
        var document = await api.Content.ReadFromJsonAsync<StudentCrosswordDocument>(JsonOptions);
        Assert.That(api.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(document, Is.Not.Null);
        Assert.That(document!.Id, Is.EqualTo(builtIn.Id));
        Assert.That(document.Title, Is.EqualTo(builtIn.Title));
        Assert.That(document.Across.Count + document.Down.Count, Is.EqualTo(builtIn.Layout.PlacedCount));
    }

    private async Task<CrosswordDetails> SeedCatCrossword()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICrosswordService>();
        var layout = CrosswordLayout.FromPlacements(
            3,
            3,
            [
                new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                new CrosswordPlacement(2, 0, 2, CrosswordDirection.Down, "ТОК", "электричество")
            ]);
        var id = await service.Create("Информатика", folderId: null, layout);
        return await service.GetById(id);
    }
}
