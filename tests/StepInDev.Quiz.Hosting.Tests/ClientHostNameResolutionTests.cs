using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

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
        await Task.Delay(100);
        Assert.That(await ReadHostName(factory, body!.AttemptId), Is.Null);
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
        await Task.Delay(100);
        Assert.That(await ReadHostName(factory, body!.AttemptId), Is.Null);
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

    private static StudentHostFactory CreateFactory(ReverseDnsLookup lookup) =>
        new(builder => builder.Services.AddSingleton(lookup));

    private static async Task<HttpResponseMessage> CreateAttempt(HttpClient client, string code, string fullName) =>
        await client.PostAsJsonAsync($"/api/quizzes/{code}/attempts", new CreateAttemptRequest(fullName), JsonOptions);

    private static async Task<string?> WaitForHostName(StudentHostFactory factory, Guid attemptId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            var hostName = await ReadHostName(factory, attemptId);
            if (!string.IsNullOrWhiteSpace(hostName))
            {
                return hostName;
            }

            await Task.Delay(25);
        }

        return await ReadHostName(factory, attemptId);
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
}
