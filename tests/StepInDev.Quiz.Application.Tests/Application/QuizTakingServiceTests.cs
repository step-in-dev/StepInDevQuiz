using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizTakingServiceTests
{
    private static readonly string[] MatchingTerms =
    [
        "photosynthesis",
        "respiration",
        "transpiration"
    ];

    private static readonly string[] MatchingMeanings =
    [
        "plants make food from light",
        "cells release energy",
        "water leaves the plant"
    ];

    [Test]
    public async Task GetStudentDocument_StripsAnswerKeysAndMapsTypes()
    {
        var (service, id, singleId, multiId, openId, correctId, firstCorrectId, secondCorrectId, wrongId) =
            await SeedMixedQuiz();

        var document = await service.GetStudentDocument(id);

        Assert.That(document.FormatVersion, Is.EqualTo(QuizTakingService.StudentDocumentFormatVersion));
        Assert.That(document.Id, Is.EqualTo(id.ToString()));
        Assert.That(document.Version, Is.EqualTo(QuizTakingService.StudentDocumentVersion));
        Assert.That(document.Title, Is.EqualTo("Classroom check"));
        Assert.That(document.Questions, Has.Count.EqualTo(3));

        Assert.That(document.Questions[0].Id, Is.EqualTo(singleId.ToString()));
        Assert.That(document.Questions[0].Type, Is.EqualTo(QuizTakingService.SingleChoiceType));
        Assert.That(document.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(document.Questions[0].Choices[0].Id, Is.EqualTo(correctId.ToString()));
        Assert.That(document.Questions[0].Choices[0].Text, Is.EqualTo("4"));
        Assert.That(document.Questions[0].Choices[1].Id, Is.EqualTo(wrongId.ToString()));

        Assert.That(document.Questions[1].Id, Is.EqualTo(multiId.ToString()));
        Assert.That(document.Questions[1].Type, Is.EqualTo(QuizTakingService.MultipleChoiceType));
        Assert.That(document.Questions[1].Choices, Has.Count.EqualTo(3));
        Assert.That(document.Questions[1].Choices.Select(choice => choice.Id), Does.Contain(firstCorrectId.ToString()));
        Assert.That(document.Questions[1].Choices.Select(choice => choice.Id), Does.Contain(secondCorrectId.ToString()));

        Assert.That(document.Questions[2].Id, Is.EqualTo(openId.ToString()));
        Assert.That(document.Questions[2].Type, Is.EqualTo(QuizTakingService.OpenTextType));
        Assert.That(document.Questions[2].Choices, Is.Empty);

        var json = System.Text.Json.JsonSerializer.Serialize(document);
        Assert.That(json, Does.Not.Contain("IsCorrect"));
        Assert.That(json, Does.Not.Contain("isCorrect"));
        Assert.That(json, Does.Not.Contain("AcceptedAnswer"));
        Assert.That(json, Does.Not.Contain("acceptedAnswer"));
        Assert.That(json, Does.Not.Contain("Paris"));
    }

    [Test]
    public async Task GetStudentDocument_EmptyTitle_UsesUntitled()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        await drafts.Save(new QuizDraft(
            id,
            "  ",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Prompt",
                    QuestionType.OpenText,
                    "A",
                    [])
            ]));

        var document = await taking.GetStudentDocument(id);

        Assert.That(document.Title, Is.EqualTo(QuizTakingService.UntitledTitle));
    }

    [Test]
    public void GetStudentDocument_MissingId_Throws()
    {
        var taking = new QuizTakingService(new FakeQuizRepository());
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => taking.GetStudentDocument(missingId));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public async Task GetStudentDocument_EmptyQuiz_ThrowsNotReady()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();

        var ex = Assert.ThrowsAsync<QuizNotReadyException>(() => taking.GetStudentDocument(id));

        Assert.That(ex!.QuizId, Is.EqualTo(id));
        Assert.That(ex.Issues.Select(issue => issue.Message), Has.Some.Contain("нет вопросов"));
    }

    [Test]
    public async Task GetStudentDocument_IncompleteQuestion_ThrowsNotReady()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        await drafts.Save(new QuizDraft(
            id,
            "Draft",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(Guid.NewGuid(), "A", false),
                        new ChoiceDraft(Guid.NewGuid(), "B", false)
                    ])
            ]));

        var ex = Assert.ThrowsAsync<QuizNotReadyException>(() => taking.GetStudentDocument(id));

        Assert.That(ex!.Issues.Select(issue => issue.Message), Has.Some.Contain("ровно один верный вариант"));
    }

    [Test]
    public async Task List_OmitsNotReadyQuizzes()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var emptyId = await drafts.Create();
        var readyId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            readyId,
            "Ready",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(Guid.NewGuid(), "A", true),
                        new ChoiceDraft(Guid.NewGuid(), "B", false)
                    ])
            ]));

        var list = await taking.List();

        Assert.That(list.Select(item => item.Id), Is.EquivalentTo(new[] { readyId }));
        Assert.That(list.Select(item => item.Id), Does.Not.Contain(emptyId));
    }

    [Test]
    public async Task GetStudentDocument_ShufflesOrderStepsAwayFromStoredOrder()
    {
        var (taking, id, questionId, firstId, secondId, thirdId) = await SeedOrderQuiz();

        var document = await taking.GetStudentDocument(id);

        Assert.That(document.Questions, Has.Count.EqualTo(1));
        Assert.That(document.Questions[0].Id, Is.EqualTo(questionId.ToString()));
        Assert.That(document.Questions[0].Type, Is.EqualTo(QuizTakingService.OrderType));
        var served = document.Questions[0].Choices.Select(choice => choice.Id).ToList();
        var stored = new[] { firstId.ToString(), secondId.ToString(), thirdId.ToString() };
        Assert.That(served, Is.EquivalentTo(stored));
        Assert.That(served, Is.Not.EqualTo(stored));
        var json = System.Text.Json.JsonSerializer.Serialize(document);
        Assert.That(json, Does.Not.Contain("IsCorrect"));
        Assert.That(json, Does.Not.Contain("isCorrect"));
    }

    [Test]
    public async Task Grade_ScoresAllThreeTypes()
    {
        var (service, id, singleId, multiId, openId, correctId, firstCorrectId, secondCorrectId, _) =
            await SeedMixedQuiz();

        var grade = await service.Grade(
            id,
            new QuizSubmission(
            [
                new SubmittedAnswer(singleId, [correctId], null),
                new SubmittedAnswer(multiId, [secondCorrectId, firstCorrectId], null),
                new SubmittedAnswer(openId, null, "  paris ")
            ]));

        Assert.That(grade.Correct, Is.EqualTo(3));
        Assert.That(grade.Total, Is.EqualTo(3));
        Assert.That(grade.Questions.Select(item => item.IsCorrect), Is.All.True);
        Assert.That(grade.Questions.Select(item => item.QuestionId), Is.EqualTo(new[] { singleId, multiId, openId }));
    }

    [Test]
    public async Task Grade_WrongAndMissingAnswers_CountAsIncorrect()
    {
        var (service, id, singleId, multiId, openId, _, firstCorrectId, _, wrongId) =
            await SeedMixedQuiz();

        var grade = await service.Grade(
            id,
            new QuizSubmission(
            [
                new SubmittedAnswer(singleId, [wrongId], null),
                new SubmittedAnswer(multiId, [firstCorrectId], null),
                new SubmittedAnswer(openId, null, "Lyon")
            ]));

        Assert.That(grade.Correct, Is.EqualTo(0));
        Assert.That(grade.Total, Is.EqualTo(3));
        Assert.That(grade.Questions.Single(item => item.QuestionId == singleId).IsCorrect, Is.False);
        Assert.That(grade.Questions.Single(item => item.QuestionId == multiId).IsCorrect, Is.False);
        Assert.That(grade.Questions.Single(item => item.QuestionId == openId).IsCorrect, Is.False);
    }

    [Test]
    public async Task Grade_OpenText_IsCaseInsensitiveAndTrimmed()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        var questionId = Guid.NewGuid();
        await drafts.Save(new QuizDraft(
            id,
            "Geography",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital of France?", QuestionType.OpenText, " Paris", [])
            ]));

        var grade = await taking.Grade(id, new QuizSubmission([new SubmittedAnswer(questionId, null, "PARIS")]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task Grade_MultipleChoiceWithoutCorrectChoice_ThrowsNotReady()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        var questionId = Guid.NewGuid();
        await drafts.Save(new QuizDraft(
            id,
            "None",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    questionId,
                    "Pick none",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(Guid.NewGuid(), "A", false),
                        new ChoiceDraft(Guid.NewGuid(), "B", false)
                    ])
            ]));

        var ex = Assert.ThrowsAsync<QuizNotReadyException>(() => taking.Grade(id, new QuizSubmission([])));

        Assert.That(ex!.Issues.Select(issue => issue.Message), Has.Some.Contain("не отмечен верный вариант"));
    }

    [Test]
    public async Task Grade_UnansweredSingleChoiceAndOpenText_AreIncorrect()
    {
        var (service, id, _, _, _, _, _, _, _) = await SeedMixedQuiz();

        var grade = await service.Grade(id, new QuizSubmission([]));

        Assert.That(grade.Correct, Is.EqualTo(0));
        Assert.That(grade.Total, Is.EqualTo(3));
        Assert.That(grade.Questions.Select(item => item.IsCorrect), Is.All.False);
    }

    [Test]
    public async Task Grade_Order_AcceptsStoredSequence()
    {
        var (taking, id, questionId, firstId, secondId, thirdId) = await SeedOrderQuiz();

        var grade = await taking.Grade(
            id,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId, thirdId], null)]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task Grade_Order_RejectsWrongPermutationAndMissing()
    {
        var (taking, id, questionId, firstId, secondId, thirdId) = await SeedOrderQuiz();

        var wrong = await taking.Grade(
            id,
            new QuizSubmission([new SubmittedAnswer(questionId, [secondId, firstId, thirdId], null)]));
        var partial = await taking.Grade(
            id,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId], null)]));
        var missing = await taking.Grade(id, new QuizSubmission([]));

        Assert.That(wrong.Questions[0].IsCorrect, Is.False);
        Assert.That(partial.Questions[0].IsCorrect, Is.False);
        Assert.That(missing.Questions[0].IsCorrect, Is.False);
    }

    [Test]
    public async Task GetStudentDocument_ShufflesMatchingMeaningsAwayFromStoredOrder()
    {
        var (taking, id, questionId, firstId, secondId, thirdId) = await SeedMatchingQuiz();

        var document = await taking.GetStudentDocument(id);

        Assert.That(document.Questions, Has.Count.EqualTo(1));
        Assert.That(document.Questions[0].Id, Is.EqualTo(questionId.ToString()));
        Assert.That(document.Questions[0].Type, Is.EqualTo(QuizTakingService.MatchingType));
        Assert.That(document.Questions[0].Terms, Is.EqualTo(MatchingTerms));
        var served = document.Questions[0].Choices.Select(choice => choice.Id).ToList();
        var stored = new[] { firstId.ToString(), secondId.ToString(), thirdId.ToString() };
        Assert.That(served, Is.EquivalentTo(stored));
        Assert.That(served, Is.Not.EqualTo(stored));
        Assert.That(document.Questions[0].Choices.Select(choice => choice.Text), Is.EquivalentTo(MatchingMeanings));
        var json = System.Text.Json.JsonSerializer.Serialize(document);
        Assert.That(json, Does.Not.Contain("IsCorrect"));
        Assert.That(json, Does.Not.Contain("isCorrect"));
        Assert.That(json, Does.Not.Contain("\"Match\""));
        Assert.That(json, Does.Not.Contain("\"match\""));
    }

    [Test]
    public async Task Grade_Matching_AcceptsStoredSequence()
    {
        var (taking, id, questionId, firstId, secondId, thirdId) = await SeedMatchingQuiz();

        var grade = await taking.Grade(
            id,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId, thirdId], null)]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(grade.Questions[0].IsCorrect, Is.True);
    }

    [Test]
    public async Task Grade_Matching_RejectsWrongPermutationAndMissing()
    {
        var (taking, id, questionId, firstId, secondId, thirdId) = await SeedMatchingQuiz();

        var wrong = await taking.Grade(
            id,
            new QuizSubmission([new SubmittedAnswer(questionId, [secondId, firstId, thirdId], null)]));
        var partial = await taking.Grade(
            id,
            new QuizSubmission([new SubmittedAnswer(questionId, [firstId, secondId], null)]));
        var missing = await taking.Grade(id, new QuizSubmission([]));

        Assert.That(wrong.Questions[0].IsCorrect, Is.False);
        Assert.That(partial.Questions[0].IsCorrect, Is.False);
        Assert.That(missing.Questions[0].IsCorrect, Is.False);
    }

    [Test]
    public void Grade_MissingId_Throws()
    {
        var taking = new QuizTakingService(new FakeQuizRepository());
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(
            () => taking.Grade(missingId, new QuizSubmission([])));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public async Task List_ReturnsSummaries()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        await drafts.Save(new QuizDraft(
            id,
            "Listed",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(Guid.NewGuid(), "A", true),
                        new ChoiceDraft(Guid.NewGuid(), "B", false)
                    ])
            ]));

        var list = await taking.List();

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Id, Is.EqualTo(id));
        Assert.That(list[0].Title, Is.EqualTo("Listed"));
    }

    private static async Task<(
        QuizTakingService Service,
        Guid QuizId,
        Guid SingleId,
        Guid MultiId,
        Guid OpenId,
        Guid CorrectId,
        Guid FirstCorrectId,
        Guid SecondCorrectId,
        Guid WrongId)> SeedMixedQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        var singleId = Guid.NewGuid();
        var multiId = Guid.NewGuid();
        var openId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var multiWrongId = Guid.NewGuid();

        await drafts.Save(new QuizDraft(
            id,
            "Classroom check",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    singleId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(correctId, "4", true),
                        new ChoiceDraft(wrongId, "5", false)
                    ]),
                new QuestionDraft(
                    multiId,
                    "Which are vowels?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(firstCorrectId, "A", true),
                        new ChoiceDraft(secondCorrectId, "E", true),
                        new ChoiceDraft(multiWrongId, "B", false)
                    ]),
                new QuestionDraft(
                    openId,
                    "Capital of France?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]));

        return (taking, id, singleId, multiId, openId, correctId, firstCorrectId, secondCorrectId, wrongId);
    }

    private static async Task<(
        QuizTakingService Taking,
        Guid QuizId,
        Guid QuestionId,
        Guid FirstId,
        Guid SecondId,
        Guid ThirdId)> SeedOrderQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();

        await drafts.Save(new QuizDraft(
            id,
            "Layers",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    questionId,
                    "Put the steps in order.",
                    QuestionType.Order,
                    string.Empty,
                    [
                        new ChoiceDraft(firstId, "Select the sky", false),
                        new ChoiceDraft(secondId, "Choose the sky layer", false),
                        new ChoiceDraft(thirdId, "Choose Invert", false)
                    ])
            ]));

        return (taking, id, questionId, firstId, secondId, thirdId);
    }

    private static async Task<(
        QuizTakingService Taking,
        Guid QuizId,
        Guid QuestionId,
        Guid FirstId,
        Guid SecondId,
        Guid ThirdId)> SeedMatchingQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var drafts = new QuizDraftService(repository, time);
        var taking = new QuizTakingService(repository);
        var id = await drafts.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();

        await drafts.Save(new QuizDraft(
            id,
            "Biology",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    questionId,
                    "Match each term to its meaning.",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new ChoiceDraft(firstId, "photosynthesis", false, "plants make food from light"),
                        new ChoiceDraft(secondId, "respiration", false, "cells release energy"),
                        new ChoiceDraft(thirdId, "transpiration", false, "water leaves the plant")
                    ])
            ]));

        return (taking, id, questionId, firstId, secondId, thirdId);
    }
}
