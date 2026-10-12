using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDraftServiceTests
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
    public async Task Create_ThenList_ReturnsTheNewDraft()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);

        var id = await service.Create();
        var list = await service.List();
        var draft = await service.GetById(id);

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Id, Is.EqualTo(id));
        Assert.That(list[0].Title, Is.Empty);
        Assert.That(list[0].UpdatedAt, Is.EqualTo(time.UtcNow));
        Assert.That(QuizCode.IsValid(draft.Code), Is.True);
    }

    [Test]
    public async Task SaveAndGet_RoundTripEmptyDraft()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        time.UtcNow = time.UtcNow.AddMinutes(10);

        await service.Save(new QuizDraft(id, string.Empty, "AAAA2B", time.UtcNow, time.UtcNow, []));
        var loaded = await service.GetById(id);

        Assert.That(loaded.Title, Is.Empty);
        Assert.That(loaded.Questions, Is.Empty);
        Assert.That(loaded.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public async Task SaveAndGet_RoundTripSingleChoiceAnswerKey()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var draft = new QuizDraft(
            id,
            "Arithmetic",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    questionId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(correctId, "4", true),
                        new ChoiceDraft(otherId, "5", false)
                    ])
            ]);

        await service.Save(draft);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Title, Is.EqualTo("Arithmetic"));
        Assert.That(loaded.Questions, Has.Count.EqualTo(1));
        Assert.That(loaded.Questions[0].Id, Is.EqualTo(questionId));
        Assert.That(loaded.Questions[0].Prompt, Is.EqualTo("What is 2 + 2?"));
        Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.Empty);
        Assert.That(loaded.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(loaded.Questions[0].Choices[0].Id, Is.EqualTo(correctId));
        Assert.That(loaded.Questions[0].Choices[0].IsCorrect, Is.True);
        Assert.That(loaded.Questions[0].Choices[1].Id, Is.EqualTo(otherId));
        Assert.That(loaded.Questions[0].Choices[1].IsCorrect, Is.False);
    }

    [Test]
    public async Task SaveAndGet_RoundTripMultipleChoiceAnswerKey()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var draft = new QuizDraft(
            id,
            "Languages",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    questionId,
                    "Which are vowels?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(firstCorrectId, "A", true),
                        new ChoiceDraft(secondCorrectId, "E", true),
                        new ChoiceDraft(otherId, "B", false)
                    ])
            ]);

        await service.Save(draft);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions, Has.Count.EqualTo(1));
        Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.MultipleChoice));
        Assert.That(loaded.Questions[0].Choices, Has.Count.EqualTo(3));
        Assert.That(loaded.Questions[0].Choices[0].IsCorrect, Is.True);
        Assert.That(loaded.Questions[0].Choices[1].IsCorrect, Is.True);
        Assert.That(loaded.Questions[0].Choices[2].IsCorrect, Is.False);
    }

    [Test]
    public async Task SaveAndGet_RoundTripOpenTextAnswerKey()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var draft = new QuizDraft(
            id,
            "Geography",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    questionId,
                    "Capital of France?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);

        await service.Save(draft);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions, Has.Count.EqualTo(1));
        Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.EqualTo("Paris"));
        Assert.That(loaded.Questions[0].Choices, Is.Empty);
    }

    [Test]
    public async Task SaveAndGet_RoundTripOrderSteps()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        var draft = new QuizDraft(
            id,
            "Layers",
            "AAAA2B",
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
            ]);

        await service.Save(draft);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions, Has.Count.EqualTo(1));
        Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(loaded.Questions[0].Choices.Select(choice => choice.Id), Is.EqualTo(new[] { firstId, secondId, thirdId }));
        Assert.That(loaded.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.Empty);
    }

    [Test]
    public async Task SaveAndGet_RoundTripMatchingPairs()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        var draft = new QuizDraft(
            id,
            "Biology",
            "AAAA2B",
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
            ]);

        await service.Save(draft);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions, Has.Count.EqualTo(1));
        Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.Matching));
        Assert.That(loaded.Questions[0].Choices.Select(choice => choice.Id), Is.EqualTo(new[] { firstId, secondId, thirdId }));
        Assert.That(loaded.Questions[0].Choices.Select(choice => choice.Text), Is.EqualTo(MatchingTerms));
        Assert.That(loaded.Questions[0].Choices.Select(choice => choice.Match), Is.EqualTo(MatchingMeanings));
        Assert.That(loaded.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.Empty);
    }

    [Test]
    public async Task SaveAndGet_RoundTripOpenTextEmptyAcceptedAnswer()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        var draft = new QuizDraft(
            id,
            "Writing",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    Guid.NewGuid(),
                    "Describe your day.",
                    QuestionType.OpenText,
                    string.Empty,
                    [])
            ]);

        await service.Save(draft);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.Empty);
        Assert.That(loaded.Questions[0].Choices, Is.Empty);
    }

    [Test]
    public async Task SaveAndGet_RoundTripIncompleteOrderAndMatchingDrafts()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);
        var id = await service.Create();
        var orderId = Guid.NewGuid();
        var matchingId = Guid.NewGuid();
        var draft = new QuizDraft(
            id,
            "WIP",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    orderId,
                    "Order",
                    QuestionType.Order,
                    string.Empty,
                    [
                        new ChoiceDraft(Guid.NewGuid(), "First", false),
                        new ChoiceDraft(Guid.NewGuid(), "Second", false)
                    ]),
                new QuestionDraft(
                    matchingId,
                    "Match",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new ChoiceDraft(Guid.NewGuid(), "term", false, "meaning"),
                        new ChoiceDraft(Guid.NewGuid(), "other", false, string.Empty)
                    ])
            ]);

        await service.Save(draft);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions, Has.Count.EqualTo(2));
        Assert.That(loaded.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(loaded.Questions[1].Choices, Has.Count.EqualTo(2));
        Assert.That(loaded.Questions[1].Choices[1].Match, Is.Empty);
        Assert.That(QuizDraftReadiness.IsReady(loaded), Is.False);
    }

    [Test]
    public async Task Delete_RemovesQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new QuizDraftService(new FakeQuizRepository(), time);
        var id = await service.Create();

        await service.Delete(id);

        var library = await service.ListLibrary();
        Assert.That(library, Is.Empty);
    }

    [Test]
    public void Delete_MissingId_Throws()
    {
        var service = new QuizDraftService(new FakeQuizRepository(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => service.Delete(missingId));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public void GetById_MissingId_Throws()
    {
        var service = new QuizDraftService(new FakeQuizRepository(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => service.GetById(missingId));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public void Save_MissingId_Throws()
    {
        var service = new QuizDraftService(new FakeQuizRepository(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();
        var draft = new QuizDraft(missingId, "Gone", "AAAA2B", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, []);

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => service.Save(draft));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public async Task List_OrdersNewestFirst()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizDraftService(repository, time);

        var olderId = await service.Create();
        time.UtcNow = time.UtcNow.AddHours(1);
        var newerId = await service.Create();

        var list = await service.List();

        Assert.That(list.Select(item => item.Id), Is.EqualTo(new[] { newerId, olderId }));
    }

    [Test]
    public async Task Create_WithFolder_AssignsFolderId()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var folders = new QuizFolderService(repository, time);
        var drafts = new QuizDraftService(repository, time);
        var folderId = await folders.Create("Algebra");

        var quizId = await drafts.Create(folderId);
        var library = await drafts.ListLibrary();

        Assert.That(library, Has.Count.EqualTo(1));
        Assert.That(library[0].Id, Is.EqualTo(quizId));
        Assert.That(library[0].FolderId, Is.EqualTo(folderId));
    }

    [Test]
    public async Task MoveToFolder_UpdatesLibraryEntry()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var folders = new QuizFolderService(repository, time);
        var drafts = new QuizDraftService(repository, time);
        var folderId = await folders.Create("Geometry");
        var quizId = await drafts.Create();

        time.UtcNow = time.UtcNow.AddMinutes(5);
        await drafts.MoveToFolder(quizId, folderId);

        var library = await drafts.ListLibrary();
        Assert.That(library[0].FolderId, Is.EqualTo(folderId));

        await drafts.MoveToFolder(quizId, null);
        library = await drafts.ListLibrary();
        Assert.That(library[0].FolderId, Is.Null);
    }

    [Test]
    public void Create_MissingFolder_Throws()
    {
        var service = new QuizDraftService(new FakeQuizRepository(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizFolderNotFoundException>(() => service.Create(missingId));

        Assert.That(ex!.FolderId, Is.EqualTo(missingId));
    }
}
