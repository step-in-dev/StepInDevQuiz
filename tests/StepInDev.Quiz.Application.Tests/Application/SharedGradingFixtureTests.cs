using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class SharedGradingFixtureTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [Test]
    public async Task Grade_MatchesSharedFixtureCases()
    {
        var fixturePath = Path.GetFullPath(Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..", "..", "..", "tests", "fixtures", "grading-cases.json"));
        Assert.That(File.Exists(fixturePath), Is.True, fixturePath);

        var cases = JsonSerializer.Deserialize<List<GradingCase>>(
            await File.ReadAllTextAsync(fixturePath),
            JsonOptions) ?? [];
        Assert.That(cases, Is.Not.Empty);

        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var defaults = new FakeNewQuizDefaultsStore(
            new NewQuizDefaults(QuizMode.Practice, QuizLimits.DefaultTimeLimitMinutes));
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), defaults, time);
        var taking = new QuizTakingService(
            repository,
            new FakeQuizImageRepository(),
            new QuizAttemptService(repository, new FakeQuizAttemptRepository(), new FakeQuizRunRepository(), time));

        foreach (var gradingCase in cases)
        {
            var quizId = await quizService.Create();
            var content = await quizService.GetById(quizId);
            var question = BuildQuestion(gradingCase);
            await quizService.Save(content with
            {
                Title = gradingCase.Name,
                Mode = QuizMode.Practice,
                Questions = [question]
            });
            content = await quizService.GetById(quizId);

            var submission = new QuizSubmission([BuildAnswer(gradingCase, question.Id)]);
            var grade = await taking.Grade(content.Code, submission);
            var expectedPoints = gradingCase.ExpectedPoints
                ?? (gradingCase.ExpectedCorrect ? gradingCase.Question.Points : 0);
            Assert.That(
                grade.Questions.Single().IsCorrect,
                Is.EqualTo(gradingCase.ExpectedCorrect),
                gradingCase.Name);
            Assert.That(grade.Correct, Is.EqualTo(expectedPoints), gradingCase.Name);
            Assert.That(
                grade.Questions.Single().EarnedPoints,
                Is.EqualTo(expectedPoints),
                gradingCase.Name);
        }
    }

    private static QuestionContent BuildQuestion(GradingCase gradingCase)
    {
        var id = GuidFromKey(gradingCase.Question.Id);
        return gradingCase.Question.Type switch
        {
            "single-choice" => new QuestionContent(
                id,
                gradingCase.Question.Id,
                QuestionType.SingleChoice,
                string.Empty,
                BuildChoiceContents(gradingCase),
                gradingCase.Question.Points),
            "multiple-choice" => new QuestionContent(
                id,
                gradingCase.Question.Id,
                QuestionType.MultipleChoice,
                string.Empty,
                BuildChoiceContents(gradingCase),
                gradingCase.Question.Points),
            "open-text" => new QuestionContent(
                id,
                gradingCase.Question.Id,
                QuestionType.OpenText,
                gradingCase.Question.AcceptedAnswer ?? string.Empty,
                [],
                gradingCase.Question.Points),
            "order" => new QuestionContent(
                id,
                gradingCase.Question.Id,
                QuestionType.Order,
                string.Empty,
                (gradingCase.Question.Sequence ?? []).Select(key =>
                    new ChoiceContent(GuidFromKey(key), key, false)).ToList(),
                gradingCase.Question.Points),
            "matching" => new QuestionContent(
                id,
                gradingCase.Question.Id,
                QuestionType.Matching,
                string.Empty,
                (gradingCase.Question.Sequence ?? []).Select((key, index) =>
                    new ChoiceContent(GuidFromKey(key), $"t{index}", false, key)).ToList(),
                gradingCase.Question.Points),
            _ => throw new InvalidOperationException(gradingCase.Question.Type)
        };
    }

    private static List<ChoiceContent> BuildChoiceContents(GradingCase gradingCase)
    {
        var correct = gradingCase.Question.CorrectChoiceIds ?? [];
        var answerKeys = ReadStringKeys(gradingCase.Answer);
        var all = correct.Concat(answerKeys).Distinct(StringComparer.Ordinal).ToList();
        if (all.Count < 2)
        {
            all.Add("extra");
        }

        return all.Select(key =>
                new ChoiceContent(GuidFromKey(key), key, correct.Contains(key, StringComparer.Ordinal)))
            .ToList();
    }

    private static SubmittedAnswer BuildAnswer(GradingCase gradingCase, Guid questionId)
    {
        if (gradingCase.Question.Type == "open-text")
        {
            return new SubmittedAnswer(questionId, null, gradingCase.Answer.GetString());
        }

        return new SubmittedAnswer(
            questionId,
            ReadStringKeys(gradingCase.Answer).Select(GuidFromKey).ToList(),
            null);
    }

    private static IEnumerable<string> ReadStringKeys(JsonElement answer)
    {
        if (answer.ValueKind == JsonValueKind.String)
        {
            yield return answer.GetString()!;
            yield break;
        }

        if (answer.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in answer.EnumerateArray())
            {
                yield return item.GetString()!;
            }
        }
    }

    private static Guid GuidFromKey(string key)
    {
        var bytes = new byte[16];
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        Array.Copy(hash, bytes, 16);
        return new Guid(bytes);
    }

    private sealed record GradingCase(
        string Name,
        FixtureQuestion Question,
        JsonElement Answer,
        bool ExpectedCorrect,
        int? ExpectedPoints = null);

    private sealed record FixtureQuestion(
        string Id,
        string Type,
        int Points,
        string[]? CorrectChoiceIds,
        string? AcceptedAnswer,
        string[]? Sequence);
}
