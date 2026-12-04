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
public sealed class QuizTakingApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private static readonly string[] MatchingTerms =
    [
        "photosynthesis",
        "respiration",
        "transpiration"
    ];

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
    public async Task GetStudentDocument_OmitsAnswerKeys()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Practice);

        var response = await _client.GetAsync($"/api/quizzes/{seeded.Code}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Does.Not.Contain("isCorrect"));
        Assert.That(body, Does.Not.Contain("acceptedAnswer"));

        var document = JsonSerializer.Deserialize<StudentTestDocument>(body, JsonOptions);
        Assert.That(document, Is.Not.Null);
        Assert.That(document!.Title, Is.EqualTo("Arithmetic"));
        Assert.That(document.TimeLimitMinutes, Is.Null);
        Assert.That(document.Questions, Has.Count.EqualTo(1));
        Assert.That(document.Questions[0].Type, Is.EqualTo(QuizTakingService.SingleChoiceType));
        Assert.That(document.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(document.Questions[0].Choices[0].Text, Is.EqualTo("4"));
        Assert.That(document.Questions[0].Choices[1].Text, Is.EqualTo("5"));
    }

    [Test]
    public async Task Submit_ReturnsScore()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Practice);
        var payload = new QuizSubmission(
        [
            new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)
        ]);

        var response = await _client.PostAsJsonAsync($"/api/quizzes/{seeded.Code}/submit", payload, JsonOptions);
        var grade = await response.Content.ReadFromJsonAsync<QuizGrade>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(grade, Is.Not.Null);
        Assert.That(grade!.Correct, Is.EqualTo(1));
        Assert.That(grade.Total, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task Submit_MultipleChoice_ReturnsPartialCredit()
    {
        var questionId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var code = await SeedQuiz(
            "Vowels",
            "Отметьте гласные.",
            QuestionType.MultipleChoice,
            string.Empty,
            [
                new ChoiceContent(firstCorrectId, "A", true),
                new ChoiceContent(secondCorrectId, "E", true),
                new ChoiceContent(wrongId, "B", false)
            ],
            questionId,
            points: 2);
        await SetQuizMode(code, QuizMode.Practice);

        var response = await _client.PostAsJsonAsync(
            $"/api/quizzes/{code}/submit",
            new QuizSubmission(
            [
                new SubmittedAnswer(questionId, [firstCorrectId, secondCorrectId, wrongId], null)
            ]),
            JsonOptions);
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(body);
        Assert.That(json.RootElement.GetProperty("correct").GetInt32(), Is.EqualTo(1));
        Assert.That(json.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
        var question = json.RootElement.GetProperty("questions")[0];
        Assert.That(question.GetProperty("isCorrect").GetBoolean(), Is.False);
        Assert.That(question.GetProperty("earnedPoints").GetInt32(), Is.EqualTo(1));
        Assert.That(question.GetProperty("totalPoints").GetInt32(), Is.EqualTo(2));
    }

    [Test]
    public async Task GetStudentDocument_MatchingOmitsMatchKeyAndShufflesMeanings()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var id = await SeedQuiz(
            "Biology",
            "Match each term to its meaning.",
            QuestionType.Matching,
            string.Empty,
            [
                new ChoiceContent(firstId, "photosynthesis", false, "plants make food from light"),
                new ChoiceContent(secondId, "respiration", false, "cells release energy"),
                new ChoiceContent(thirdId, "transpiration", false, "water leaves the plant")
            ],
            questionId);
        await SetQuizMode(id, QuizMode.Practice);

        var response = await _client.GetAsync($"/api/quizzes/{id}");
        var body = await response.Content.ReadAsStringAsync();
        var document = JsonSerializer.Deserialize<StudentTestDocument>(body, JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Does.Not.Contain("isCorrect"));
        Assert.That(body, Does.Not.Contain("\"match\""));
        Assert.That(document, Is.Not.Null);
        Assert.That(document!.Questions[0].Type, Is.EqualTo(QuizTakingService.MatchingType));
        Assert.That(document.Questions[0].Terms, Is.EqualTo(MatchingTerms));
        var served = document.Questions[0].Choices.Select(choice => choice.Id).ToList();
        var stored = new[] { firstId.ToString(), secondId.ToString(), thirdId.ToString() };
        Assert.That(served, Is.EquivalentTo(stored));
        Assert.That(served, Is.Not.EqualTo(stored));
    }

    [Test]
    public async Task Submit_MatchingReturnsScore()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var id = await SeedQuiz(
            "Biology",
            "Match each term to its meaning.",
            QuestionType.Matching,
            string.Empty,
            [
                new ChoiceContent(firstId, "photosynthesis", false, "plants make food from light"),
                new ChoiceContent(secondId, "respiration", false, "cells release energy"),
                new ChoiceContent(thirdId, "transpiration", false, "water leaves the plant")
            ],
            questionId);
        await SetQuizMode(id, QuizMode.Practice);

        var response = await _client.PostAsJsonAsync(
            $"/api/quizzes/{id}/submit",
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId, thirdId], null)]),
            JsonOptions);
        var grade = await response.Content.ReadFromJsonAsync<QuizGrade>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(grade, Is.Not.Null);
        Assert.That(grade!.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task GetStudentDocument_UnknownCode_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/api/quizzes/ZZZZZZ");
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        using var document = JsonDocument.Parse(body);
        Assert.That(document.RootElement.GetProperty("error").GetString(), Does.Contain("ZZZZZZ"));
        Assert.That(document.RootElement.TryGetProperty("issues", out _), Is.False);
    }

    [Test]
    public async Task GetStudentDocument_GuidShapedPath_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/quizzes/{Guid.NewGuid()}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetStudentDocument_EmptyQuiz_ReturnsBadRequest()
    {
        var code = await CreateEmptyQuizCode();

        var response = await _client.GetAsync($"/api/quizzes/{code}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using var document = JsonDocument.Parse(body);
        Assert.That(document.RootElement.GetProperty("error").GetString(), Does.Contain("нет вопросов"));
        var issues = document.RootElement.GetProperty("issues");
        Assert.That(issues.GetArrayLength(), Is.EqualTo(1));
        var first = issues[0];
        Assert.That(first.GetProperty("questionId").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(first.GetProperty("questionNumber").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(first.GetProperty("message").GetString(), Is.EqualTo("В тесте нет вопросов."));
        // Player reads camelCase field names only.
        Assert.That(body, Does.Not.Contain("QuestionId"));
        Assert.That(body, Does.Not.Contain("\"Error\""));
    }

    [Test]
    public async Task Health_ReturnsOkStatus()
    {
        var response = await _client.GetAsync("/health");
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var document = JsonDocument.Parse(body);
        Assert.That(document.RootElement.GetProperty("status").GetString(), Is.EqualTo("ok"));
        Assert.That(body, Does.Not.Contain("\"Status\""));
    }

    [Test]
    public async Task HomePage_ShowsJoinForm()
    {
        var response = await _client.GetAsync("/");
        var home = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
        Assert.That(home, Does.Contain("action=\"/join\""));
        Assert.That(home, Does.Contain("name=\"code\""));
        Assert.That(home, Does.Contain("autofocus"));
        Assert.That(home, Does.Contain("/shell.css"));
        Assert.That(home, Does.Contain("/favicon.svg?v="));
        Assert.That(home, Does.Not.Contain("favicon.ico"));
        Assert.That(home, Does.Not.Contain("/take/"));
    }

    [Test]
    public async Task Favicon_IsServed()
    {
        var svg = await _client.GetAsync("/favicon.svg");
        Assert.That(svg.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(svg.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/svg+xml"));
        var svgBytes = await svg.Content.ReadAsByteArrayAsync();
        Assert.That(svgBytes.Length, Is.GreaterThan(0));
        Assert.That(System.Text.Encoding.UTF8.GetString(svgBytes), Does.Contain("svg"));
    }

    [Test]
    public async Task Join_ValidCode_RedirectsToTake()
    {
        var seeded = await SeedArithmeticQuiz();
        using var client = _factory.CreateClient();

        var response = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", seeded.Code)]));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo($"/take/{seeded.Code}"));
    }

    [Test]
    public async Task Join_UnknownCode_ShowsError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", "ZZZZZZ")]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
        Assert.That(body, Does.Contain("class=\"error\""));
        Assert.That(body, Does.Contain("action=\"/join\""));
        Assert.That(body, Does.Contain("value=\"ZZZZZZ\""));
        Assert.That(body, Does.Contain("autofocus"));
    }

    [Test]
    public async Task Join_InvalidCode_KeepsEnteredValue()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync(
            "/join",
            new FormUrlEncodedContent([new KeyValuePair<string, string>("code", "ab")]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
        Assert.That(body, Does.Contain("class=\"error\""));
        Assert.That(body, Does.Contain("value=\"ab\""));
        Assert.That(body, Does.Contain("autofocus"));
    }

    [Test]
    public async Task TakePage_HostsPlayerBootstrapForCode()
    {
        var seeded = await SeedArithmeticQuiz();

        var response = await _client.GetAsync($"/take/{seeded.Code}");
        var take = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
        Assert.That(take, Does.Contain("stepindev-quiz-session"));
        Assert.That(take, Does.Contain($"""src="/api/quizzes/{seeded.Code}"""));
        Assert.That(take, Does.Contain("/player.iife.js"));
        Assert.That(take, Does.Contain("/page-chrome.css"));
    }

    [Test]
    public async Task TakingSettings_PracticeMode_OmitsCollectionAndTimeLimit()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Practice);

        var response = await _client.GetAsync($"/api/quizzes/{seeded.Code}/taking");
        var body = await response.Content.ReadFromJsonAsync<TakingSettingsResponse>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
        Assert.That(body, Is.Not.Null);
        Assert.That(body!.CollectStudentInfo, Is.False);
        Assert.That(body.TimeLimitMinutes, Is.Null);
    }

    [Test]
    public async Task GetStudentDocument_IncludesQuizTimeLimit()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control, timeLimitMinutes: 25);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Ann"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        var response = await _client.GetAsync(
            $"/api/quizzes/{seeded.Code}?attemptId={created!.AttemptId}");
        var document = await response.Content.ReadFromJsonAsync<StudentTestDocument>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        Assert.That(response.Headers.CacheControl?.NoCache, Is.True);
        Assert.That(document, Is.Not.Null);
        Assert.That(document!.TimeLimitMinutes, Is.EqualTo(25));
        Assert.That(document.ForwardOnly, Is.True);
        Assert.That(document.Practice, Is.False);
        Assert.That(document.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
        Assert.That(document.Questions, Has.All.Property("Points").EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [TestCase(QuestionShuffle.None, "none")]
    [TestCase(QuestionShuffle.ByPoints, "byPoints")]
    [TestCase(QuestionShuffle.All, "all")]
    public async Task GetStudentDocument_SerializesQuestionShuffleAsCamelCaseMember(
        QuestionShuffle questionShuffle,
        string expectedJson)
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control, questionShuffle: questionShuffle);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Ann"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        var response = await _client.GetAsync(
            $"/api/quizzes/{seeded.Code}?attemptId={created!.AttemptId}");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.That(json.RootElement.GetProperty("questionShuffle").GetString(), Is.EqualTo(expectedJson));
        Assert.That(
            json.RootElement.GetProperty("questions")[0].GetProperty("points").GetInt32(),
            Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task GetStudentDocument_PracticeMode_DisablesForwardOnly()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Practice);

        var response = await _client.GetAsync($"/api/quizzes/{seeded.Code}");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.That(json.RootElement.TryGetProperty("forwardOnly", out var forwardOnly), Is.True);
        Assert.That(forwardOnly.ValueKind, Is.EqualTo(JsonValueKind.False));
        Assert.That(json.RootElement.GetProperty("practice").GetBoolean(), Is.True);
        Assert.That(json.RootElement.TryGetProperty("questionShuffle", out _), Is.False);
    }

    [Test]
    public async Task TakingSettings_IncludesQuizTimeLimit()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control, timeLimitMinutes: 25);

        var response = await _client.GetAsync($"/api/quizzes/{seeded.Code}/taking");
        var body = await response.Content.ReadFromJsonAsync<TakingSettingsResponse>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Is.Not.Null);
        Assert.That(body!.CollectStudentInfo, Is.True);
        Assert.That(body.TimeLimitMinutes, Is.EqualTo(25));
        Assert.That(body.Practice, Is.False);
    }

    [Test]
    public async Task CreateAttempt_WhenCollectionOff_ReturnsBadRequest()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Practice);

        var response = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Ann"),
            JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task CreateAttempt_PersistsClientIpBeforeProgress()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);

        Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(created, Is.Not.Null);

        await using var scope = _factory.Services.CreateAsyncScope();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var quiz = await repository.GetByCode(seeded.Code);
        var listed = await attempts.ListByQuizId(quiz!.Id);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Id, Is.EqualTo(created!.AttemptId));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("127.0.0.1"));
        Assert.That(listed[0].Correct, Is.Null);
    }

    [Test]
    public async Task AttemptFlow_WithCollectionEnabled_PersistsSubmission()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);

        Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(created, Is.Not.Null);

        var documentResponse = await _client.GetAsync(
            $"/api/quizzes/{seeded.Code}?attemptId={created!.AttemptId}");
        Assert.That(documentResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var submit = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                created.AttemptId),
            JsonOptions);
        var grade = await submit.Content.ReadFromJsonAsync<QuizGrade>(JsonOptions);

        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(grade!.Correct, Is.EqualTo(1));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
            var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var quiz = await repository.GetByCode(seeded.Code);
            var listed = await attempts.ListByQuizId(quiz!.Id);
            Assert.That(listed, Has.Count.EqualTo(1));
            Assert.That(listed[0].ClientIpAddress, Is.EqualTo("127.0.0.1"));
        }

        var second = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                created.AttemptId),
            JsonOptions);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Progress_PersistsLiveScoreWhileOpened_ThenSubmitLocks()
    {
        var seeded = await SeedArithmeticQuiz();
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
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                created!.AttemptId,
                FocusLossCount: 2),
            JsonOptions);

        Assert.That(progress.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await progress.Content.ReadAsStringAsync(), Is.Empty);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
            var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var quiz = await repository.GetByCode(seeded.Code);
            var listed = await attempts.ListByQuizId(quiz!.Id);
            Assert.That(listed, Has.Count.EqualTo(1));
            Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
            Assert.That(listed[0].Correct, Is.EqualTo(1));
            Assert.That(listed[0].Total, Is.EqualTo(1));
            Assert.That(listed[0].FocusLossCount, Is.EqualTo(2));
            Assert.That(listed[0].SubmittedAt, Is.Null);
            Assert.That(listed[0].ClientIpAddress, Is.EqualTo("127.0.0.1"));
        }

        var submit = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                created.AttemptId,
                FocusLossCount: 2),
            JsonOptions);
        var grade = await submit.Content.ReadFromJsonAsync<QuizGrade>(JsonOptions);

        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(grade!.Correct, Is.EqualTo(1));

        var afterSubmit = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/progress",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                created.AttemptId,
                FocusLossCount: 3),
            JsonOptions);
        Assert.That(afterSubmit.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Submit_AfterAttemptDeleted_RecreatesWhenFullNameProvided()
    {
        var seeded = await SeedArithmeticQuiz();
        await SetQuizMode(seeded.Code, QuizMode.Control);

        var create = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/attempts",
            new CreateAttemptRequest("Иван Иванов"),
            JsonOptions);
        var created = await create.Content.ReadFromJsonAsync<CreateAttemptResponse>(JsonOptions);
        Assert.That(created, Is.Not.Null);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
            await attempts.DeleteAttempt(created!.AttemptId);
        }

        var submit = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                created.AttemptId,
                "Иван Иванов"),
            JsonOptions);
        var grade = await submit.Content.ReadFromJsonAsync<QuizGrade>(JsonOptions);

        Assert.That(submit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(grade!.Correct, Is.EqualTo(1));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
            var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var quiz = await repository.GetByCode(seeded.Code);
            var listed = await attempts.ListByQuizId(quiz!.Id);
            Assert.That(listed, Has.Count.EqualTo(1));
            Assert.That(listed[0].Id, Is.EqualTo(created.AttemptId));
            Assert.That(listed[0].FullName, Is.EqualTo("Иван Иванов"));
            Assert.That(listed[0].Correct, Is.EqualTo(1));
            Assert.That(listed[0].ClientIpAddress, Is.EqualTo("127.0.0.1"));
        }

        var second = await _client.PostAsJsonAsync(
            $"/api/quizzes/{seeded.Code}/submit",
            new QuizSubmission(
                [new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)],
                created.AttemptId,
                "Иван Иванов"),
            JsonOptions);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    private async Task SetQuizMode(
        string code,
        QuizMode mode,
        int timeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes,
        QuestionShuffle questionShuffle = QuestionShuffle.All)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var quiz = await repository.GetByCode(code);
        Assert.That(quiz, Is.Not.Null);
        var content = await quizService.GetById(quiz!.Id);
        await quizService.Save(content with
        {
            Mode = mode,
            TimeLimitMinutes = timeLimitMinutes,
            QuestionShuffle = questionShuffle
        });
    }

    [Test]
    public async Task GetImage_ReturnsCachedBytesForReferencedImage()
    {
        var seeded = await SeedQuizWithImage();
        await SetQuizMode(seeded.Code, QuizMode.Practice);

        var response = await _client.GetAsync($"/api/quizzes/{seeded.Code}/images/{seeded.ImageId}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(response.Headers.CacheControl?.Public, Is.True);
        Assert.That(response.Headers.CacheControl?.MaxAge?.TotalSeconds, Is.EqualTo(31536000));
        Assert.That(response.Headers.CacheControl?.ToString(), Does.Contain("immutable"));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.That(bytes.Length, Is.GreaterThan(0));
    }

    [Test]
    public async Task GetImage_ReturnsNotFoundForUnknownImage()
    {
        var seeded = await SeedQuizWithImage();
        await SetQuizMode(seeded.Code, QuizMode.Practice);
        var unknown = new string('f', 64);

        var response = await _client.GetAsync($"/api/quizzes/{seeded.Code}/images/{unknown}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetImage_ReturnsNotFoundForStoredButUnreferencedImage()
    {
        var seeded = await SeedQuizWithImage();
        await SetQuizMode(seeded.Code, QuizMode.Practice);

        await using var scope = _factory.Services.CreateAsyncScope();
        var imageService = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
        var orphan = await imageService.Store(Convert.FromBase64String(
            "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQH/wAALCAABAAEBAREA/9oACAEBAAA/AP/Z"));

        var response = await _client.GetAsync($"/api/quizzes/{seeded.Code}/images/{orphan.Id}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetImage_ReturnsBadRequestForNotReadyQuiz()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var imageService = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
        var stored = await imageService.Store(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            id,
            "Not ready",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", false),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ],
                    ImageId: stored.Id)
            ]));

        await SetQuizMode(existing.Code, QuizMode.Practice);
        var response = await _client.GetAsync($"/api/quizzes/{existing.Code}/images/{stored.Id}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    private async Task<SeededQuiz> SeedArithmeticQuiz()
    {
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var code = await SeedQuiz(
            "Arithmetic",
            "What is 2 + 2?",
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(correctId, "4", true),
                new ChoiceContent(otherId, "5", false)
            ],
            questionId);

        return new SeededQuiz(code, questionId, correctId);
    }

    private async Task<(string Code, string ImageId)> SeedQuizWithImage()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var imageService = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
        var stored = await imageService.Store(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            id,
            "Diagram",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "What is shown?",
                    QuestionType.OpenText,
                    "pixel",
                    [],
                    ImageId: stored.Id)
            ]));
        return (existing.Code, stored.Id);
    }

    private async Task<string> SeedQuiz(
        string title,
        string prompt,
        QuestionType type,
        string acceptedAnswer,
        IReadOnlyList<ChoiceContent> choices,
        Guid? questionId = null,
        int points = QuizLimits.DefaultQuestionPoints)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var id = await quizService.Create();
        var now = DateTimeOffset.UtcNow;
        var existing = await quizService.GetById(id);
        await quizService.Save(new QuizContent(
            id,
            title,
            existing.Code,
            now,
            now,
            [new QuestionContent(questionId ?? Guid.NewGuid(), prompt, type, acceptedAnswer, choices, points)]));
        return existing.Code;
    }

    private async Task<string> CreateEmptyQuizCode()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var id = await quizService.Create();
        return (await quizService.GetById(id)).Code;
    }

    private sealed record SeededQuiz(string Code, Guid QuestionId, Guid CorrectId);
}
