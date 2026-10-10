using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Api.Tests.Api;

[TestFixture]
public sealed class QuizTakingApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] MatchingTerms =
    [
        "photosynthesis",
        "respiration",
        "transpiration"
    ];

    private QuizApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new QuizApiFactory();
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

        var response = await _client.GetAsync($"/api/quizzes/{seeded.QuizId}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Does.Not.Contain("isCorrect"));
        Assert.That(body, Does.Not.Contain("acceptedAnswer"));

        var document = JsonSerializer.Deserialize<StudentTestDocument>(body, JsonOptions);
        Assert.That(document, Is.Not.Null);
        Assert.That(document!.Title, Is.EqualTo("Arithmetic"));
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
        var payload = new QuizSubmission(
        [
            new SubmittedAnswer(seeded.QuestionId, [seeded.CorrectId], null)
        ]);

        var response = await _client.PostAsJsonAsync($"/api/quizzes/{seeded.QuizId}/submit", payload, JsonOptions);
        var grade = await response.Content.ReadFromJsonAsync<QuizGrade>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(grade, Is.Not.Null);
        Assert.That(grade!.Correct, Is.EqualTo(1));
        Assert.That(grade.Total, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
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
                new ChoiceDraft(firstId, "photosynthesis", false, "plants make food from light"),
                new ChoiceDraft(secondId, "respiration", false, "cells release energy"),
                new ChoiceDraft(thirdId, "transpiration", false, "water leaves the plant")
            ],
            questionId);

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
                new ChoiceDraft(firstId, "photosynthesis", false, "plants make food from light"),
                new ChoiceDraft(secondId, "respiration", false, "cells release energy"),
                new ChoiceDraft(thirdId, "transpiration", false, "water leaves the plant")
            ],
            questionId);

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
    public async Task GetStudentDocument_UnknownId_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/quizzes/{Guid.NewGuid()}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetStudentDocument_EmptyQuiz_ReturnsBadRequest()
    {
        var id = await CreateEmptyQuiz();

        var response = await _client.GetAsync($"/api/quizzes/{id}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(body, Does.Contain("нет вопросов"));
        Assert.That(body, Does.Contain("issues"));
    }

    [Test]
    public async Task HomePage_OmitsNotReadyQuizzes()
    {
        var emptyId = await CreateEmptyQuiz();
        var seeded = await SeedArithmeticQuiz();

        var home = await _client.GetStringAsync("/");

        Assert.That(home, Does.Contain($"/take/{seeded.QuizId}"));
        Assert.That(home, Does.Not.Contain($"/take/{emptyId}"));
    }

    [Test]
    public async Task HomePage_ListsQuizAndTakePageHostsPlayer()
    {
        var seeded = await SeedArithmeticQuiz();

        var home = await _client.GetStringAsync("/");
        Assert.That(home, Does.Contain($"/take/{seeded.QuizId}"));
        Assert.That(home, Does.Contain("Arithmetic"));

        var take = await _client.GetStringAsync($"/take/{seeded.QuizId}");
        Assert.That(take, Does.Contain($"src=\"/api/quizzes/{seeded.QuizId}\""));
        Assert.That(take, Does.Contain("stepindev-player"));
        Assert.That(take, Does.Contain("/player.iife.js"));
    }

    [Test]
    public async Task HomePage_EscapesQuizTitle()
    {
        await SeedQuiz("<script>alert(1)</script>", "Prompt", QuestionType.OpenText, "A", []);

        var home = await _client.GetStringAsync("/");

        Assert.That(home, Does.Contain("&lt;script&gt;alert(1)&lt;/script&gt;"));
        Assert.That(home, Does.Not.Contain("<script>alert(1)</script>"));
    }

    private async Task<SeededQuiz> SeedArithmeticQuiz()
    {
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var id = await SeedQuiz(
            "Arithmetic",
            "What is 2 + 2?",
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceDraft(correctId, "4", true),
                new ChoiceDraft(otherId, "5", false)
            ],
            questionId);

        return new SeededQuiz(id, questionId, correctId);
    }

    private async Task<Guid> CreateEmptyQuiz()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var drafts = scope.ServiceProvider.GetRequiredService<IQuizDraftService>();
        return await drafts.Create();
    }

    private async Task<Guid> SeedQuiz(
        string title,
        string prompt,
        QuestionType type,
        string acceptedAnswer,
        IReadOnlyList<ChoiceDraft> choices,
        Guid? questionId = null)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var drafts = scope.ServiceProvider.GetRequiredService<IQuizDraftService>();
        var id = await drafts.Create();
        var now = DateTimeOffset.UtcNow;
        await drafts.Save(new QuizDraft(
            id,
            title,
            now,
            now,
            [new QuestionDraft(questionId ?? Guid.NewGuid(), prompt, type, acceptedAnswer, choices)]));
        return id;
    }

    private sealed record SeededQuiz(Guid QuizId, Guid QuestionId, Guid CorrectId);
}
