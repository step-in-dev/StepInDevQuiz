using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class ClientHostNameResolutionTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    [TestCase("  pc-05.school.local.  ", "10.0.0.8", "pc-05.school.local")]
    [TestCase("pc-05.school.local", "10.0.0.8", "pc-05.school.local")]
    [TestCase("CAB12-03", "10.0.0.8", "CAB12-03")]
    public void NormalizeHostName_TrimsAndKeepsFqdn(string raw, string ip, string expected)
    {
        Assert.That(ClientHostNameResolver.NormalizeHostName(raw, ip), Is.EqualTo(expected));
    }

    [TestCase("192.168.1.10", "192.168.1.10")]
    [TestCase("::1", "::1")]
    [TestCase("10.0.0.8", "192.168.1.10")]
    [TestCase("   ", "10.0.0.8")]
    [TestCase(null, "10.0.0.8")]
    public void NormalizeHostName_RejectsIpLiteralsAndBlank(string? raw, string ip)
    {
        Assert.That(ClientHostNameResolver.NormalizeHostName(raw, ip), Is.Null);
    }

    [Test]
    public void NormalizeHostName_RejectsLongerThan255()
    {
        var tooLong = new string('a', QuizAttemptLimits.ClientHostNameMaxLength + 1);
        Assert.That(ClientHostNameResolver.NormalizeHostName(tooLong, "10.0.0.8"), Is.Null);
    }

    [Test]
    public async Task CreateAttempt_ResolvesAndPersistsClientHostName()
    {
        using var factory = CreateFactory((_, _) => Task.FromResult<string?>("pc-05.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(body, Is.Not.Null);

        var hostName = await WaitForHostName(factory, body!.AttemptId);
        Assert.That(hostName, Is.EqualTo("pc-05.school.local"));
    }

    [Test]
    public async Task SecondAttemptFromSameIp_UsesCachedLookup()
    {
        var lookups = 0;
        using var factory = CreateFactory((_, _) =>
        {
            Interlocked.Increment(ref lookups);
            return Task.FromResult<string?>("pc-05.school.local");
        });
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);

        var first = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        var firstBody = await first.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(await WaitForHostName(factory, firstBody!.AttemptId), Is.EqualTo("pc-05.school.local"));

        var second = await CreateAttempt(client, seeded.Code, "Петрова Анна");
        var secondBody = await second.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(await WaitForHostName(factory, secondBody!.AttemptId), Is.EqualTo("pc-05.school.local"));
        Assert.That(lookups, Is.EqualTo(1));
    }

    [Test]
    public async Task LookupFailure_LeavesHostNameNullAndDoesNotFailRequest()
    {
        var lookupCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var factory = CreateFactory((_, _) =>
        {
            lookupCalled.TrySetResult();
            throw new SocketException();
        });
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);

        await lookupCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await AssertHostNameStaysNull(factory, body!.AttemptId);
    }

    [Test]
    public async Task LookupReturningIpLiteral_LeavesHostNameNull()
    {
        var lookupCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var factory = CreateFactory((_, _) =>
        {
            lookupCalled.TrySetResult();
            return Task.FromResult<string?>("127.0.0.1");
        });
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);

        await lookupCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await AssertHostNameStaysNull(factory, body!.AttemptId);
    }

    [Test]
    public async Task FailedLookup_ThenSubmit_ResolvesClientHostName()
    {
        var lookups = 0;
        using var factory = CreateFactory((_, _) =>
        {
            if (Interlocked.Increment(ref lookups) == 1)
            {
                throw new SocketException();
            }

            return Task.FromResult<string?>("pc-05.school.local");
        });
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(body, Is.Not.Null);
        await WaitForLookupCount(() => lookups, 1);
        Assert.That(await ReadHostName(factory, body!.AttemptId), Is.Null);

        var submit = await client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                body.AttemptId),
            JsonOptions);
        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await WaitForHostName(factory, body.AttemptId), Is.EqualTo("pc-05.school.local"));
    }

    [Test]
    public async Task Progress_PersistsClientHostName()
    {
        using var factory = CreateFactory((_, _) => Task.FromResult<string?>("pc-05.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(body, Is.Not.Null);

        var progress = await client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/progress",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                body!.AttemptId),
            JsonOptions);
        Assert.That(progress.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await WaitForHostName(factory, body.AttemptId), Is.EqualTo("pc-05.school.local"));
    }

    [Test]
    public async Task Progress_IpChange_ClearsOldHostNameAndResolvesNew()
    {
        using var factory = CreateFactory((ip, _) =>
            Task.FromResult<string?>(ip == "10.0.0.9" ? "pc-09.school.local" : "pc-05.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(body, Is.Not.Null);
        Assert.That(await WaitForHostName(factory, body!.AttemptId), Is.EqualTo("pc-05.school.local"));

        using var progress = new HttpRequestMessage(HttpMethod.Post, $"/api/quizzes/{seeded.Code}/progress")
        {
            Content = JsonContent.Create(
                new QuizSubmission(
                    [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                    body.AttemptId),
                options: JsonOptions)
        };
        progress.Headers.Add("X-StepInDev-Test-Client-Ip", "10.0.0.9");
        var progressResponse = await client.SendAsync(progress);
        Assert.That(progressResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await WaitForHostName(factory, body.AttemptId, "pc-09.school.local"), Is.EqualTo("pc-09.school.local"));

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
        var loaded = await repository.GetById(body.AttemptId);
        Assert.That(loaded!.ClientIpAddress, Is.EqualTo("10.0.0.9"));
        Assert.That(loaded.ClientHostName, Is.EqualTo("pc-09.school.local"));
    }

    [Test]
    public async Task Progress_IpChangeBack_RestoresCachedHostName()
    {
        using var factory = CreateFactory((ip, _) =>
            Task.FromResult<string?>(ip == "10.0.0.9" ? null : "pc-05.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(body, Is.Not.Null);
        Assert.That(await WaitForHostName(factory, body!.AttemptId), Is.EqualTo("pc-05.school.local"));

        await PostProgressFromIp(client, seeded, body.AttemptId, "10.0.0.9");
        await AssertHostNameStaysNull(factory, body.AttemptId);

        await PostProgressFromIp(client, seeded, body.AttemptId, "127.0.0.1");
        Assert.That(await WaitForHostName(factory, body.AttemptId), Is.EqualTo("pc-05.school.local"));
    }

    [Test]
    public async Task RecreateOnSubmit_ResolvesAndPersistsClientHostName()
    {
        using var factory = CreateFactory((_, _) => Task.FromResult<string?>("cab12-03.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlQuiz(factory);
        var created = await CreateAttempt(client, seeded.Code, "Иван Иванов");
        var body = await created.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(body, Is.Not.Null);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
            await attempts.DeleteAttempt(body!.AttemptId);
        }

        var submit = await client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                body.AttemptId,
                "Иван Иванов"),
            JsonOptions);
        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await WaitForHostName(factory, body.AttemptId), Is.EqualTo("cab12-03.school.local"));
    }

    [Test]
    public async Task TypingCreateAttempt_ResolvesAndPersistsClientHostName()
    {
        using var factory = CreateFactory((_, _) => Task.FromResult<string?>("pc-05.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlTypingText(factory);
        var attemptId = await CreateTypingAttempt(client, seeded.Code, "Иван Иванов");

        Assert.That(await WaitForTypingHostName(factory, attemptId), Is.EqualTo("pc-05.school.local"));
    }

    [Test]
    public async Task TypingProgress_SameIpSkipsExtraLookup_AndIpChangeResolvesNew()
    {
        var lookups = 0;
        using var factory = CreateFactory((ip, _) =>
        {
            Interlocked.Increment(ref lookups);
            return Task.FromResult<string?>(ip == "10.0.0.9" ? "pc-09.school.local" : "pc-05.school.local");
        });
        using var client = factory.CreateClient();
        var seeded = await SeedControlTypingText(factory);
        var attemptId = await CreateTypingAttempt(client, seeded.Code, "Иван Иванов");
        Assert.That(await WaitForTypingHostName(factory, attemptId), Is.EqualTo("pc-05.school.local"));
        Assert.That(lookups, Is.EqualTo(1));

        await PostTypingProgressFromIp(client, seeded, attemptId, "127.0.0.1");
        await Task.Delay(150);
        Assert.That(lookups, Is.EqualTo(1));
        Assert.That(await ReadTypingHostName(factory, attemptId), Is.EqualTo("pc-05.school.local"));

        await PostTypingProgressFromIp(client, seeded, attemptId, "10.0.0.9");
        Assert.That(await WaitForTypingHostName(factory, attemptId, "pc-09.school.local"), Is.EqualTo("pc-09.school.local"));

        await using var scope = factory.Services.CreateAsyncScope();
        var loaded = await scope.ServiceProvider.GetRequiredService<ITypingAttemptRepository>().GetById(attemptId);
        Assert.That(loaded!.ClientIpAddress, Is.EqualTo("10.0.0.9"));
        Assert.That(loaded.ClientHostName, Is.EqualTo("pc-09.school.local"));
    }

    [Test]
    public async Task TypingFailedLookup_ThenSubmit_ResolvesClientHostName()
    {
        var lookups = 0;
        using var factory = CreateFactory((_, _) =>
            Interlocked.Increment(ref lookups) == 1
                ? throw new SocketException()
                : Task.FromResult<string?>("pc-05.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlTypingText(factory);
        var attemptId = await CreateTypingAttempt(client, seeded.Code, "Иван Иванов");
        await WaitForLookupCount(() => lookups, 1);
        Assert.That(await ReadTypingHostName(factory, attemptId), Is.Null);

        var submit = await PostTypingSubmit(client, seeded, attemptId);
        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await WaitForTypingHostName(factory, attemptId), Is.EqualTo("pc-05.school.local"));
    }

    [Test]
    public async Task TypingRecreateOnSubmit_ResolvesAndPersistsClientHostName()
    {
        using var factory = CreateFactory((_, _) => Task.FromResult<string?>("cab12-03.school.local"));
        using var client = factory.CreateClient();
        var seeded = await SeedControlTypingText(factory);
        var attemptId = await CreateTypingAttempt(client, seeded.Code, "Иван Иванов");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ITypingAttemptService>().DeleteAttempt(attemptId);
        }

        var submit = await PostTypingSubmit(client, seeded, attemptId, "Иван Иванов");
        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await WaitForTypingHostName(factory, attemptId), Is.EqualTo("cab12-03.school.local"));
    }

    private static StudentHostFactory CreateFactory(ReverseDnsLookup lookup) =>
        new(builder => builder.Services.AddSingleton(lookup));

    private static async Task<HttpResponseMessage> CreateAttempt(HttpClient client, string code, string fullName) =>
        await client.PostAsJsonAsync($"/api/quizzes/{code}/attempts", new CreateAttemptRequest(fullName), JsonOptions);

    private static async Task PostProgressFromIp(
        HttpClient client,
        SeededQuiz seeded,
        Guid attemptId,
        string ipAddress)
    {
        using var progress = new HttpRequestMessage(HttpMethod.Post, $"/api/quizzes/{seeded.Code}/progress")
        {
            Content = JsonContent.Create(
                new QuizSubmission(
                    [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                    attemptId),
                options: JsonOptions)
        };
        progress.Headers.Add("X-StepInDev-Test-Client-Ip", ipAddress);
        var response = await client.SendAsync(progress);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    private static async Task<Guid> CreateTypingAttempt(HttpClient client, string code, string fullName)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/typing/texts/{code}/attempts",
            new CreateAttemptRequest(fullName),
            JsonOptions);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await response.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(body, Is.Not.Null);
        return body!.AttemptId;
    }

    private static async Task PostTypingProgressFromIp(
        HttpClient client,
        SeededTypingText seeded,
        Guid attemptId,
        string ipAddress)
    {
        using var progress = new HttpRequestMessage(HttpMethod.Post, $"/api/typing/texts/{seeded.Code}/progress")
        {
            Content = JsonContent.Create(new TypingProgressRequest(attemptId, 5, seeded.Length), options: JsonOptions)
        };
        progress.Headers.Add("X-StepInDev-Test-Client-Ip", ipAddress);
        var response = await client.SendAsync(progress);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    private static Task<HttpResponseMessage> PostTypingSubmit(
        HttpClient client,
        SeededTypingText seeded,
        Guid attemptId,
        string? fullName = null) =>
        client.PostAsJsonAsync(
            $"/api/typing/texts/{seeded.Code}/submit",
            new TypingSubmitRequest(attemptId, 15_000, seeded.Length, seeded.Length, 0, FullName: fullName),
            JsonOptions);

    private static Task<string?> WaitForTypingHostName(
        StudentHostFactory factory,
        Guid attemptId,
        string? expected = null) =>
        WaitForHostNameCore(() => ReadTypingHostName(factory, attemptId), expected);

    private static async Task<string?> ReadTypingHostName(StudentHostFactory factory, Guid attemptId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ITypingAttemptRepository>().GetById(attemptId))
            ?.ClientHostName;
    }

    private static async Task<SeededTypingText> SeedControlTypingText(StudentHostFactory factory)
    {
        const string body = "кот сидит дома.";
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingTextService>();
        var id = await service.Create("Контроль", TypingLanguage.Ru, body, folderId: null);
        await service.Update(id, "Контроль", TypingLanguage.Ru, body, TypingMode.Control, allowHints: false);
        var saved = await service.GetById(id);
        return new SeededTypingText(saved.Code, body.Length);
    }

    private static Task<string?> WaitForHostName(
        StudentHostFactory factory,
        Guid attemptId,
        string? expected = null) =>
        WaitForHostNameCore(() => ReadHostName(factory, attemptId), expected);

    private static async Task<string?> WaitForHostNameCore(
        Func<Task<string?>> readHostName,
        string? expected = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            var hostName = await readHostName();
            if (!string.IsNullOrWhiteSpace(hostName)
                && (expected is null || string.Equals(hostName, expected, StringComparison.Ordinal)))
            {
                return hostName;
            }

            await Task.Delay(25);
        }

        return await readHostName();
    }

    private static async Task AssertHostNameStaysNull(StudentHostFactory factory, Guid attemptId)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(400);
        while (DateTime.UtcNow < deadline)
        {
            Assert.That(await ReadHostName(factory, attemptId), Is.Null);
            await Task.Delay(25);
        }
    }

    private static async Task WaitForLookupCount(Func<int> lookups, int expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (lookups() >= expected)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.That(lookups(), Is.GreaterThanOrEqualTo(expected));
    }

    private static async Task<string?> ReadHostName(StudentHostFactory factory, Guid attemptId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
        return (await repository.GetById(attemptId))?.ClientHostName;
    }

    private static async Task<SeededQuiz> SeedControlQuiz(StudentHostFactory factory)
    {
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            id,
            "Arithmetic",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    questionId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(Guid.NewGuid(), "5", false)
                    ])
            ],
            Mode: QuizMode.Control));
        return new SeededQuiz(existing.Code, questionId, correctId);
    }

    private sealed record SeededQuiz(string Code, Guid QuestionId, Guid CorrectId);

    private sealed record SeededTypingText(string Code, int Length);
}
