using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class TypingControlApiTests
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
    public async Task TakePage_HostsTypingSessionElement()
    {
        var text = await SeedControlText();
        var response = await _client.GetAsync($"/take/{text.Code}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain("stepindev-typing-session"));
        Assert.That(html, Does.Contain($"""src="/api/typing/texts/{text.Code}"""));
    }

    [Test]
    public async Task ControlAttempt_LifecycleProgressSubmitAndLock()
    {
        var text = await SeedControlText(allowHints: false);

        var taking = await _client.GetFromJsonAsync<TypingTakingSettingsResponse>(
            $"/api/typing/texts/{text.Code}/taking",
            JsonOptions);
        Assert.Multiple(() =>
        {
            Assert.That(taking!.Practice, Is.False);
            Assert.That(taking.AllowHints, Is.False);
        });

        var missingAttempt = await _client.GetAsync($"/api/typing/texts/{text.Code}");
        Assert.That(missingAttempt.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        var createResponse = await _client.PostAsJsonAsync(
            $"/api/typing/texts/{text.Code}/attempts",
            new CreateAttemptRequest("Иванов Иван"),
            JsonOptions);
        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var created = await createResponse.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        var docResponse = await _client.GetAsync($"/api/typing/texts/{text.Code}?attemptId={created!.AttemptId}");
        Assert.That(docResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var doc = await docResponse.Content.ReadFromJsonAsync<StudentTypingTextDocument>(JsonOptions);
        Assert.That(doc!.AllowHints, Is.False);

        var progress = await _client.PostAsJsonAsync(
            $"/api/typing/texts/{text.Code}/progress",
            new TypingProgressRequest(created.AttemptId, 5, doc.Body.Length),
            JsonOptions);
        Assert.That(progress.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        var submitResponse = await _client.PostAsJsonAsync(
            $"/api/typing/texts/{text.Code}/submit",
            new TypingSubmitRequest(created.AttemptId, 15_000, 20, 19, 1, ["о"]),
            JsonOptions);
        Assert.That(submitResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var submitted = await submitResponse.Content.ReadFromJsonAsync<TypingSubmitResponse>(JsonOptions);
        Assert.Multiple(() =>
        {
            Assert.That(submitted!.Cpm, Is.EqualTo(76));
            Assert.That(submitted.Accuracy, Is.EqualTo(95.0));
            Assert.That(submitted.WeakChars, Is.EqualTo(["о"]));
        });

        var reload = await _client.GetAsync($"/api/typing/texts/{text.Code}?attemptId={created.AttemptId}");
        Assert.That(reload.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task ControlText_IsHiddenFromCatalogEndpoint()
    {
        var control = await SeedControlText();
        TypingCatalogSettings catalog;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ITypingCatalogService>();
            catalog = await service.GetSettings();
            await service.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
                EnableRu: true, EnableEn: false, EnableBe: false, ShowBuiltIn: false, ShowCustom: true));
        }

        var response = await _client.GetAsync($"/api/typing/catalog/{catalog.Code}");
        var doc = await response.Content.ReadFromJsonAsync<StudentTypingCatalogDocument>(JsonOptions);
        Assert.That(doc!.Sections, Is.Empty);

        var direct = await _client.GetAsync($"/api/typing/catalog/{catalog.Code}/texts/{control.Id}");
        Assert.That(direct.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    private async Task<TypingTextDetails> SeedControlText(bool allowHints = false)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingTextService>();
        var id = await service.Create("Контроль", TypingLanguage.Ru, "кот сидит дома.", folderId: null);
        await service.Update(id, "Контроль", TypingLanguage.Ru, "кот сидит дома.", TypingMode.Control, allowHints);
        return await service.GetById(id);
    }
}
