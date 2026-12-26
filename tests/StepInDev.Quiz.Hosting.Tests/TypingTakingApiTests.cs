using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class TypingTakingApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] EnabledBeOnly = ["be"];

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
    public async Task Join_CustomBuiltInAndCatalog_RedirectToTake()
    {
        var custom = await SeedReadyText();
        var catalog = await GetCatalogSettings();
        var builtIn = GetBuiltIn("ru-warmup-01");
        Assert.That(builtIn.Code, Has.Length.EqualTo(5));

        using var client = _factory.CreateClient();
        await AssertJoinRedirect(client, custom.Code);
        await AssertJoinRedirect(client, builtIn.Code);
        await AssertJoinRedirect(client, catalog.Code);
    }

    [TestCase("ABCD")]
    [TestCase("ABCDEFG")]
    public async Task JoinAndTake_InvalidCodeLength_ShowsFiveOrSixCharMessage(string invalidCode)
    {
        var joinResponse = await _client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", invalidCode)]));
        var joinHtml = WebUtility.HtmlDecode(await joinResponse.Content.ReadAsStringAsync());
        Assert.That(joinResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(joinHtml, Does.Contain("Введите код из 5 или 6 символов."));

        var takeResponse = await _client.GetAsync($"/take/{invalidCode}");
        var takeHtml = WebUtility.HtmlDecode(await takeResponse.Content.ReadAsStringAsync());
        Assert.That(takeResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(takeHtml, Does.Contain("Введите код из 5 или 6 символов."));
    }

    [Test]
    public async Task TakePage_HostsTypingOrCatalogElement()
    {
        var custom = await SeedReadyText();
        var catalog = await GetCatalogSettings();
        var builtIn = GetBuiltIn("be-warmup-01");

        var customTake = await _client.GetAsync($"/take/{custom.Code}");
        var customHtml = await customTake.Content.ReadAsStringAsync();
        Assert.That(customTake.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(customHtml, Does.Contain("stepindev-typing"));
        Assert.That(customHtml, Does.Contain($"""src="/api/typing/texts/{custom.Code}"""));

        var builtInTake = await _client.GetAsync($"/take/{builtIn.Code}");
        Assert.That(await builtInTake.Content.ReadAsStringAsync(), Does.Contain("stepindev-typing"));

        var catalogTake = await _client.GetAsync($"/take/{catalog.Code}");
        var catalogHtml = await catalogTake.Content.ReadAsStringAsync();
        Assert.That(catalogHtml, Does.Contain("stepindev-typing-catalog"));
        Assert.That(catalogHtml, Does.Contain($"""src="/api/typing/catalog/{catalog.Code}"""));
    }

    [Test]
    public async Task GetStudentTypingText_ReadyNotReadyAndMissing()
    {
        var ready = await SeedReadyText();
        var draft = await SeedDraftText();

        var ok = await _client.GetAsync($"/api/typing/texts/{ready.Code}");
        var okBody = await ok.Content.ReadAsStringAsync();
        using (var json = JsonDocument.Parse(okBody))
        {
            Assert.That(json.RootElement.TryGetProperty("category", out _), Is.False);
            Assert.That(json.RootElement.TryGetProperty("isBuiltIn", out _), Is.False);
        }

        var document = JsonSerializer.Deserialize<StudentTypingTextDocument>(okBody, JsonOptions);
        Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(ok.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(document!.Title, Is.EqualTo("Кот"));
        Assert.That(document.Language, Is.EqualTo("ru"));

        var notReady = await _client.GetAsync($"/api/typing/texts/{draft.Code}");
        var notReadyBody = await notReady.Content.ReadAsStringAsync();
        Assert.That(notReady.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using (var json = JsonDocument.Parse(notReadyBody))
        {
            Assert.That(json.RootElement.GetProperty("error").GetString(), Is.EqualTo("Текст ещё не готов к прохождению."));
        }

        var missing = await _client.GetAsync("/api/typing/texts/ZZZZZZ");
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetStudentCatalog_FiltersAndProtectsHiddenItems()
    {
        var catalog = await GetCatalogSettings();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ITypingCatalogService>();
            await service.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
                EnableRu: false,
                EnableEn: false,
                EnableBe: true,
                ShowBuiltIn: true,
                ShowCustom: false));
        }

        var response = await _client.GetAsync($"/api/typing/catalog/{catalog.Code}");
        var body = await response.Content.ReadAsStringAsync();
        using (var json = JsonDocument.Parse(body))
        {
            Assert.That(json.RootElement.TryGetProperty("code", out _), Is.False);
            var firstItem = json.RootElement.GetProperty("sections")[0].GetProperty("items")[0];
            Assert.That(firstItem.TryGetProperty("category", out _), Is.False);
            Assert.That(firstItem.TryGetProperty("language", out _), Is.False);
            Assert.That(firstItem.TryGetProperty("isBuiltIn", out _), Is.False);
        }

        var document = JsonSerializer.Deserialize<StudentTypingCatalogDocument>(body, JsonOptions);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(document!.EnabledLanguages, Is.EqualTo(EnabledBeOnly));
        Assert.That(document.Sections, Is.Not.Empty);
        Assert.That(document.Sections.All(section => section.Language == "be"), Is.True);
        Assert.That(document.Sections.All(section => section.Items.Count > 0), Is.True);
        Assert.That(document.Sections[0].Key, Is.EqualTo("touch_typing"));
        Assert.That(document.Sections[0].Title, Is.EqualTo("Десять пальцев"));

        var hidden = await _client.GetAsync($"/api/typing/catalog/{catalog.Code}/texts/ru-warmup-01");
        Assert.That(hidden.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        var visible = await _client.GetAsync($"/api/typing/catalog/{catalog.Code}/texts/be-warmup-01");
        var text = await visible.Content.ReadFromJsonAsync<StudentTypingTextDocument>(JsonOptions);
        Assert.That(visible.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(text!.Language, Is.EqualTo("be"));
    }

    [Test]
    public async Task GetStudentCatalog_HidesCustomGuidWhenShowCustomIsOff()
    {
        var custom = await SeedReadyText();
        var catalog = await GetCatalogSettings();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ITypingCatalogService>();
            await service.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
                EnableRu: true,
                EnableEn: true,
                EnableBe: true,
                ShowBuiltIn: true,
                ShowCustom: false));
        }

        var hidden = await _client.GetAsync($"/api/typing/catalog/{catalog.Code}/texts/{custom.Id}");
        Assert.That(hidden.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetStudentCatalog_WrongCode_DoesNotCreateConfig()
    {
        using var factory = new StudentHostFactory();
        using var client = factory.CreateClient();

        var missing = await client.GetAsync("/api/typing/catalog/ABCDEF");
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ITypingTextRepository>();
        Assert.That(await repository.GetCatalogConfig(), Is.Null);
    }

    private static async Task AssertJoinRedirect(HttpClient client, string code)
    {
        var response = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", code)]));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo($"/take/{code}"));
    }

    private async Task<TypingTextDetails> SeedReadyText()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingTextService>();
        var id = await service.Create("Кот", TypingLanguage.Ru, "кот сидит дома.", folderId: null);
        return await service.GetById(id);
    }

    private async Task<TypingTextDetails> SeedDraftText()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingTextService>();
        var id = await service.Create("Черновик", TypingLanguage.Ru, "«кот сидит дома»", folderId: null);
        return await service.GetById(id);
    }

    private async Task<TypingCatalogSettings> GetCatalogSettings()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingCatalogService>();
        return await service.GetSettings();
    }

    private BuiltInTypingText GetBuiltIn(string id)
    {
        var builtIn = _factory.Services.GetRequiredService<IBuiltInTypingTexts>();
        Assert.That(builtIn.TryGetById(id, out var text), Is.True);
        return text;
    }
}
