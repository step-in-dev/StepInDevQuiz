using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests;

[TestFixture]
public sealed class QuizProgressQuestionApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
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
    public async Task AttemptsAndProgress_TrackCurrentQuestion()
    {
        var seeded = await SeedTwoQuestionQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(created, Is.Not.Null);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
            var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var quiz = await repository.GetByCode(seeded.Code);
            var listed = await attempts.ListByQuizId(quiz!.Id);
            Assert.That(listed, Has.Count.EqualTo(1));
            Assert.That(listed[0].CurrentQuestion, Is.EqualTo(1));
            Assert.That(listed[0].QuestionCount, Is.EqualTo(2));
            Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        }

        var progress = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/progress",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.FirstQuestionId, null, "Paris")],
                created!.AttemptId,
                CurrentQuestion: 2),
            JsonOptions);
        Assert.That(progress.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
            var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var quiz = await repository.GetByCode(seeded.Code);
            var listed = await attempts.ListByQuizId(quiz!.Id);
            Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
            Assert.That(listed[0].QuestionCount, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task Progress_RejectsNonPositiveCurrentQuestion()
    {
        var seeded = await SeedTwoQuestionQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        var progress = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/progress",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.FirstQuestionId, null, "Paris")],
                created!.AttemptId,
                CurrentQuestion: 0),
            JsonOptions);

        Assert.That(progress.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await progress.Content.ReadAsStringAsync();
        Assert.That(body, Does.Contain("Номер текущего вопроса должен быть положительным."));
    }

    [Test]
    public async Task Progress_ClampsCurrentQuestionAboveCount()
    {
        var seeded = await SeedTwoQuestionQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        var progress = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/progress",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.FirstQuestionId, null, "Paris")],
                created!.AttemptId,
                CurrentQuestion: 99),
            JsonOptions);
        Assert.That(progress.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        await using var scope = _factory.Services.CreateAsyncScope();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var quiz = await repository.GetByCode(seeded.Code);
        var listed = await attempts.ListByQuizId(quiz!.Id);
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Submit_PersistsCurrentQuestion()
    {
        var seeded = await SeedTwoQuestionQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        var submit = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [
                    new SubmittedAnswer(seeded.FirstQuestionId, null, "Paris"),
                    new SubmittedAnswer(seeded.SecondQuestionId, null, "Seine")
                ],
                created!.AttemptId,
                CurrentQuestion: 2),
            JsonOptions);
        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        await using var scope = _factory.Services.CreateAsyncScope();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var quiz = await repository.GetByCode(seeded.Code);
        var listed = await attempts.ListByQuizId(quiz!.Id);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(2));

        var detail = await attempts.GetDetail(created.AttemptId);
        Assert.That(detail.AnswersJson, Does.Not.Contain("currentQuestion"));
    }

    [Test]
    public async Task Submit_RejectsNonPositiveCurrentQuestion()
    {
        var seeded = await SeedTwoQuestionQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        var submit = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.FirstQuestionId, null, "Paris")],
                created!.AttemptId,
                CurrentQuestion: 0),
            JsonOptions);

        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await submit.Content.ReadAsStringAsync();
        Assert.That(body, Does.Contain("Номер текущего вопроса должен быть положительным."));
    }

    private async Task SetQuizMode(string code, QuizMode mode)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var quiz = await repository.GetByCode(code);
        Assert.That(quiz, Is.Not.Null);
        var content = await quizService.GetById(quiz!.Id);
        await quizService.Save(content with { Mode = mode });
    }

    private async Task<SeededTwoQuestionQuiz> SeedTwoQuestionQuiz()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        var firstQuestionId = Guid.NewGuid();
        var secondQuestionId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            id,
            "Capitals",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(firstQuestionId, "Capital?", QuestionType.OpenText, "Paris", []),
                new QuestionContent(secondQuestionId, "River?", QuestionType.OpenText, "Seine", [])
            ]));
        return new SeededTwoQuestionQuiz(existing.Code, firstQuestionId, secondQuestionId);
    }

    private sealed record SeededTwoQuestionQuiz(
        string Code,
        Guid FirstQuestionId,
        Guid SecondQuestionId);
}
