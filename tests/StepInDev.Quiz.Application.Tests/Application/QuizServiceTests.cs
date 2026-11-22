using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizServiceTests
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
    public async Task Create_ThenList_ReturnsTheNewQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

        var id = await service.Create();
        var list = await service.List();
        var content = await service.GetById(id);

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Id, Is.EqualTo(id));
        Assert.That(list[0].Title, Is.Empty);
        Assert.That(list[0].UpdatedAt, Is.EqualTo(time.UtcNow));
        Assert.That(JoinCode.IsValid(content.Code), Is.True);
    }

    [Test]
    public async Task Create_AppliesNewQuizDefaults()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var defaults = new FakeNewQuizDefaultsStore(
            new NewQuizDefaults(QuizMode.Practice, 22, QuestionShuffle.ByPoints));
        var service = new QuizService(
            new FakeQuizRepository(),
            new FakeQuizImageRepository(),
            new FakeMarkScaleRepository(), defaults,
            time);

        var content = await service.GetById(await service.Create());

        Assert.That(content.Mode, Is.EqualTo(QuizMode.Practice));
        Assert.That(content.TimeLimitMinutes, Is.EqualTo(22));
        Assert.That(content.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
    }

    [Test]
    public async Task SaveAndGet_RoundTripEmptyQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        time.UtcNow = time.UtcNow.AddMinutes(10);

        await service.Save(new QuizContent(id, string.Empty, "AAAA2B", time.UtcNow, time.UtcNow, []));
        var loaded = await service.GetById(id);

        Assert.That(loaded.Title, Is.Empty);
        Assert.That(loaded.Questions, Is.Empty);
        Assert.That(loaded.UpdatedAt, Is.EqualTo(time.UtcNow));
        Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
    }

    [Test]
    public async Task SaveAndGet_RoundTripsQuestionShuffle()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var existing = await service.GetById(id);

        await service.Save(existing with
        {
            Title = "Shuffle",
            QuestionShuffle = QuestionShuffle.ByPoints,
            Questions =
            [
                new QuestionContent(Guid.NewGuid(), "Prompt", QuestionType.OpenText, "A", [])
            ]
        });

        var loaded = await service.GetById(id);

        Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
    }

    [Test]
    public async Task SaveAndGet_RoundTripSingleChoiceAnswerKey()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var content = new QuizContent(
            id,
            "Arithmetic",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(otherId, "5", false)
                    ])
            ]);

        await service.Save(content);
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
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var content = new QuizContent(
            id,
            "Languages",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Which are vowels?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(firstCorrectId, "A", true),
                        new ChoiceContent(secondCorrectId, "E", true),
                        new ChoiceContent(otherId, "B", false)
                    ])
            ]);

        await service.Save(content);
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
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var content = new QuizContent(
            id,
            "Geography",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Capital of France?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);

        await service.Save(content);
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
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        var content = new QuizContent(
            id,
            "Layers",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Put the steps in order.",
                    QuestionType.Order,
                    string.Empty,
                    [
                        new ChoiceContent(firstId, "Select the sky", false),
                        new ChoiceContent(secondId, "Choose the sky layer", false),
                        new ChoiceContent(thirdId, "Choose Invert", false)
                    ])
            ]);

        await service.Save(content);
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
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        var content = new QuizContent(
            id,
            "Biology",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Match each term to its meaning.",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new ChoiceContent(firstId, "photosynthesis", false, "plants make food from light"),
                        new ChoiceContent(secondId, "respiration", false, "cells release energy"),
                        new ChoiceContent(thirdId, "transpiration", false, "water leaves the plant")
                    ])
            ]);

        await service.Save(content);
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
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var content = new QuizContent(
            id,
            "Writing",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Describe your day.",
                    QuestionType.OpenText,
                    string.Empty,
                    [])
            ]);

        await service.Save(content);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.Empty);
        Assert.That(loaded.Questions[0].Choices, Is.Empty);
    }

    [Test]
    public async Task SaveAndGet_RoundTripIncompleteOrderAndMatchingQuestions()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var orderId = Guid.NewGuid();
        var matchingId = Guid.NewGuid();
        var content = new QuizContent(
            id,
            "WIP",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    orderId,
                    "Order",
                    QuestionType.Order,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "First", false),
                        new ChoiceContent(Guid.NewGuid(), "Second", false)
                    ]),
                new QuestionContent(
                    matchingId,
                    "Match",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "term", false, "meaning"),
                        new ChoiceContent(Guid.NewGuid(), "other", false, string.Empty)
                    ])
            ]);

        await service.Save(content);
        var loaded = await service.GetById(id);

        Assert.That(loaded.Questions, Has.Count.EqualTo(2));
        Assert.That(loaded.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(loaded.Questions[1].Choices, Has.Count.EqualTo(2));
        Assert.That(loaded.Questions[1].Choices[1].Match, Is.Empty);
        Assert.That(QuizContentReadiness.IsReady(loaded), Is.False);
    }

    [Test]
    public async Task Delete_RemovesQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new QuizService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();

        await service.Delete(id);

        var library = await service.ListLibrary();
        Assert.That(library, Is.Empty);
    }

    [Test]
    public void Delete_MissingId_Throws()
    {
        var service = new QuizService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => service.Delete(missingId));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public void GetById_MissingId_Throws()
    {
        var service = new QuizService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => service.GetById(missingId));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public void Save_MissingId_Throws()
    {
        var service = new QuizService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();
        var content = new QuizContent(missingId, "Gone", "AAAA2B", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, []);

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => service.Save(content));

        Assert.That(ex!.QuizId, Is.EqualTo(missingId));
    }

    [Test]
    public async Task List_OrdersNewestFirst()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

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
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var folderId = await folders.Create("Algebra");

        var quizId = await quizService.Create(folderId);
        var library = await quizService.ListLibrary();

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
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var folderId = await folders.Create("Geometry");
        var quizId = await quizService.Create();

        time.UtcNow = time.UtcNow.AddMinutes(5);
        await quizService.MoveToFolder(quizId, folderId);

        var library = await quizService.ListLibrary();
        Assert.That(library[0].FolderId, Is.EqualTo(folderId));

        await quizService.MoveToFolder(quizId, null);
        library = await quizService.ListLibrary();
        Assert.That(library[0].FolderId, Is.Null);
    }

    [Test]
    public void Create_MissingFolder_Throws()
    {
        var service = new QuizService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizFolderNotFoundException>(() => service.Create(missingId));

        Assert.That(ex!.FolderId, Is.EqualTo(missingId));
    }
}
