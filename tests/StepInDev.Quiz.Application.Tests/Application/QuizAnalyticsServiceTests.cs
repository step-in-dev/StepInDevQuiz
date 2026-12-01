using System.Text.Json;
using System.Text.Json.Nodes;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAnalyticsServiceTests
{
    private static readonly string[] OrderCorrectSequence = ["Шаг 1", "Шаг 2"];
    private static readonly string[] OrderWrongSequence = ["Шаг 2", "Шаг 1"];

    [Test]
    public async Task GetReport_IgnoresOpenedAttemptsAndSeparatesSkipFromWrong()
    {
        var fixture = await SeedSingleChoiceQuiz();
        await AddOpened(fixture, fixture.Time.UtcNow);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null),
            isCorrect: true);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(2),
            new SubmittedAnswer(fixture.QuestionId, [fixture.WrongId], null),
            isCorrect: false);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(3),
            new SubmittedAnswer(fixture.QuestionId, [], null),
            isCorrect: false);

        var report = await fixture.Analytics.GetReport(fixture.Quiz.Id);

        Assert.That(report.SubmittedAttempts, Is.EqualTo(3));
        Assert.That(report.Title, Is.EqualTo("Арифметика"));
        Assert.That(report.Questions, Has.Count.EqualTo(1));
        var question = report.Questions[0];
        Assert.That(question.CorrectCount, Is.EqualTo(1));
        Assert.That(question.WrongCount, Is.EqualTo(1));
        Assert.That(question.SkippedCount, Is.EqualTo(1));
        Assert.That(question.SeenCount, Is.EqualTo(3));
        Assert.That(question.CorrectPercent, Is.EqualTo(33));
        Assert.That(JsonSerializer.Serialize(report), Does.Not.Contain("Hidden Student"));
        Assert.That(question.Choices, Is.Not.Null);
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.WrongId).Count, Is.EqualTo(1));
    }

    [Test]
    public async Task GetReport_MultipleChoice_CountsEachSelection()
    {
        var fixture = await SeedMultipleChoiceQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId, fixture.SecondCorrectId], null),
            isCorrect: true);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(2),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId, fixture.WrongId], null),
            isCorrect: false);

        var question = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0];

        Assert.That(question.Type, Is.EqualTo(QuizTakingService.MultipleChoiceType));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.CorrectId).Count, Is.EqualTo(2));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.WrongId).Count, Is.EqualTo(1));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.WrongId).IsCorrect, Is.False);
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.SecondCorrectId).IsCorrect, Is.True);
    }

    [Test]
    public async Task GetReport_MultipleChoice_DeduplicatesChoiceIdsPerAttempt()
    {
        var fixture = await SeedMultipleChoiceQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(
                fixture.QuestionId,
                [fixture.CorrectId, fixture.CorrectId, fixture.SecondCorrectId],
                null),
            isCorrect: true);

        var question = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0];
        var correct = question.Choices!.Single(choice => choice.ChoiceId == fixture.CorrectId);

        Assert.That(question.SeenCount, Is.EqualTo(1));
        Assert.That(correct.Count, Is.EqualTo(1));
        Assert.That(correct.Percent, Is.EqualTo(100));
    }

    [Test]
    public async Task GetReport_OpenText_NormalizesAndBucketsRemainder()
    {
        var fixture = await SeedOpenTextQuiz();
        for (var i = 0; i < 3; i++)
        {
            await AddSubmitted(
                fixture,
                fixture.Time.UtcNow.AddMinutes(i + 1),
                new SubmittedAnswer(fixture.QuestionId, null, "paris"),
                isCorrect: true);
        }

        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(10),
            new SubmittedAnswer(fixture.QuestionId, null, "Lyon"),
            isCorrect: false);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(11),
            new SubmittedAnswer(fixture.QuestionId, null, "lyon"),
            isCorrect: false);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(12),
            new SubmittedAnswer(fixture.QuestionId, null, "LYON"),
            isCorrect: false);

        for (var i = 0; i < QuizAnalyticsService.MaxOpenTextWrongAnswers + 1; i++)
        {
            await AddSubmitted(
                fixture,
                fixture.Time.UtcNow.AddMinutes(20 + i),
                new SubmittedAnswer(fixture.QuestionId, null, $"wrong-{i}"),
                isCorrect: false);
        }

        var open = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0].OpenText;

        Assert.That(open, Is.Not.Null);
        Assert.That(open!.AcceptedAnswer, Is.EqualTo("Paris"));
        var lyon = open.WrongAnswers.Single(item => item.Text.Equals("Lyon", StringComparison.OrdinalIgnoreCase));
        Assert.That(lyon.Count, Is.EqualTo(3));
        Assert.That(lyon.Text, Is.EqualTo("Lyon"));
        Assert.That(open.WrongAnswers, Has.Count.EqualTo(QuizAnalyticsService.MaxOpenTextWrongAnswers));
        Assert.That(open.OtherWrongCount, Is.EqualTo(2));
    }

    [Test]
    public async Task GetReport_Matching_BreaksDownWrongMatchesPerTerm()
    {
        var fixture = await SeedMatchingQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId, fixture.SecondCorrectId], null),
            isCorrect: true);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(2),
            new SubmittedAnswer(fixture.QuestionId, [fixture.SecondCorrectId, fixture.CorrectId], null),
            isCorrect: false);

        var matching = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0].Matching;

        Assert.That(matching, Is.Not.Null);
        Assert.That(matching!.Terms[0].Term, Is.EqualTo("A"));
        Assert.That(matching.Terms[0].ExpectedMatch, Is.EqualTo("1"));
        Assert.That(matching.Terms[0].CorrectCount, Is.EqualTo(1));
        Assert.That(matching.Terms[0].WrongCount, Is.EqualTo(1));
        Assert.That(matching.Terms[0].WrongMatches[0].Text, Is.EqualTo("2"));
        Assert.That(matching.Terms[0].WrongMatches[0].Count, Is.EqualTo(1));
    }

    [Test]
    public async Task GetReport_Order_CollectsTopWrongSequences()
    {
        var fixture = await SeedOrderQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId, fixture.SecondCorrectId], null),
            isCorrect: true);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(2),
            new SubmittedAnswer(fixture.QuestionId, [fixture.SecondCorrectId, fixture.CorrectId], null),
            isCorrect: false);
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(3),
            new SubmittedAnswer(fixture.QuestionId, [fixture.SecondCorrectId, fixture.CorrectId], null),
            isCorrect: false);

        var order = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0].Order;

        Assert.That(order, Is.Not.Null);
        Assert.That(order!.CorrectSequence, Is.EqualTo(OrderCorrectSequence));
        Assert.That(order.WrongSequences, Has.Count.EqualTo(1));
        Assert.That(order.WrongSequences[0].Sequence, Is.EqualTo(OrderWrongSequence));
        Assert.That(order.WrongSequences[0].Count, Is.EqualTo(2));
    }

    [Test]
    public async Task GetReport_KeepsCurrentOrderAndOmitsDeletedHistoricalQuestions()
    {
        var fixture = await SeedSingleChoiceQuiz();
        var deletedId = Guid.NewGuid();
        var historical = QuizSnapshotBuilder.FromQuiz(fixture.Quiz);
        historical = historical with
        {
            Questions =
            [
                historical.Questions[0],
                new QuizSnapshotQuestion(
                    deletedId,
                    "Старый вопрос",
                    QuestionType.OpenText,
                    "да",
                    [],
                    QuizLimits.DefaultQuestionPoints)
            ]
        };

        await AddSubmittedSnapshot(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            historical,
            new QuizSubmission([
                new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null),
                new SubmittedAnswer(deletedId, null, "нет")
            ]),
            new QuizGrade(1, 2, [
                new QuestionGrade(fixture.QuestionId, true),
                new QuestionGrade(deletedId, false)
            ]));

        var secondId = Guid.NewGuid();
        await fixture.QuizService.Save(new QuizContent(
            fixture.Quiz.Id,
            "Арифметика",
            fixture.Quiz.Code,
            fixture.Time.UtcNow,
            fixture.Time.UtcNow,
            [
                new QuestionContent(
                    secondId,
                    "Новый первый",
                    QuestionType.OpenText,
                    "A",
                    []),
                new QuestionContent(
                    fixture.QuestionId,
                    "Обновлённый текст",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(fixture.CorrectId, "4", true),
                        new ChoiceContent(fixture.WrongId, "5", false)
                    ])
            ]));

        var report = await fixture.Analytics.GetReport(fixture.Quiz.Id);

        Assert.That(report.Questions, Has.Count.EqualTo(2));
        Assert.That(report.Questions[0].Prompt, Is.EqualTo("Новый первый"));
        Assert.That(report.Questions[0].SeenCount, Is.EqualTo(0));
        Assert.That(report.Questions[1].Prompt, Is.EqualTo("Обновлённый текст"));
        Assert.That(report.Questions[1].QuestionId, Is.EqualTo(fixture.QuestionId));
        Assert.That(report.Questions[1].CorrectCount, Is.EqualTo(1));
        Assert.That(report.Questions.Any(question => question.QuestionId == deletedId), Is.False);
        Assert.That(report.Questions.Any(question => question.IsDeleted), Is.False);
    }

    [Test]
    public async Task GetReport_PrefersCurrentImageIdThenSnapshotFallback()
    {
        var currentImage = QuizImage.Create(TestImages.TinyPng, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        var snapshotImage = QuizImage.Create(TestImages.TinyJpeg, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        var fixture = await SeedSingleChoiceQuiz();
        fixture.Images.Seed(currentImage);
        fixture.Images.Seed(snapshotImage);

        var snapshot = QuizSnapshotBuilder.FromQuiz(fixture.Quiz);
        snapshot = snapshot with
        {
            Questions = [snapshot.Questions[0] with { ImageId = snapshotImage.Id }]
        };
        await AddSubmittedSnapshot(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            snapshot,
            new QuizSubmission([new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null)]),
            new QuizGrade(1, 1, [new QuestionGrade(fixture.QuestionId, true)]));

        var withoutCurrent = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0];
        Assert.That(withoutCurrent.Image, Is.Not.Null);
        Assert.That(withoutCurrent.Image!.Id, Is.EqualTo(snapshotImage.Id));

        await fixture.QuizService.Save(new QuizContent(
            fixture.Quiz.Id,
            "Арифметика",
            fixture.Quiz.Code,
            fixture.Time.UtcNow,
            fixture.Time.UtcNow,
            [
                new QuestionContent(
                    fixture.QuestionId,
                    "Сколько будет 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(fixture.CorrectId, "4", true),
                        new ChoiceContent(fixture.WrongId, "5", false)
                    ],
                    ImageId: currentImage.Id)
            ]));

        var withCurrent = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0];
        Assert.That(withCurrent.Image!.Id, Is.EqualTo(currentImage.Id));
        Assert.That(withCurrent.Image.Width, Is.EqualTo(currentImage.Width));
    }

    [Test]
    public async Task GetReport_DuplicateQuestionIdsInSubmission_KeepLastAnswerAndReportSucceeds()
    {
        var fixture = await SeedSingleChoiceQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null),
            isCorrect: true);
        await AddSubmittedSnapshot(
            fixture,
            fixture.Time.UtcNow.AddMinutes(2),
            QuizSnapshotBuilder.FromQuiz(fixture.Quiz),
            new QuizSubmission([
                new SubmittedAnswer(fixture.QuestionId, [fixture.WrongId], null),
                new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null)
            ]),
            new QuizGrade(1, 1, [
                new QuestionGrade(fixture.QuestionId, false),
                new QuestionGrade(fixture.QuestionId, true)
            ]));

        var report = await fixture.Analytics.GetReport(fixture.Quiz.Id);
        var question = report.Questions[0];

        Assert.That(report.SubmittedAttempts, Is.EqualTo(2));
        Assert.That(question.SeenCount, Is.EqualTo(2));
        Assert.That(question.CorrectCount, Is.EqualTo(2));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.CorrectId).Count, Is.EqualTo(2));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.WrongId).Count, Is.EqualTo(0));
    }

    [Test]
    public async Task GetReport_DuplicateChoiceIdsInSnapshot_KeepLastChoiceAndReportSucceeds()
    {
        var fixture = await SeedSingleChoiceQuiz();
        var snapshot = QuizSnapshotBuilder.FromQuiz(fixture.Quiz);
        var question = snapshot.Questions[0];
        snapshot = snapshot with
        {
            Questions =
            [
                question with
                {
                    Choices =
                    [
                        question.Choices[0],
                        question.Choices[1],
                        question.Choices[0] with { Text = "яд", IsCorrect = false }
                    ]
                }
            ]
        };

        await AddSubmittedSnapshot(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            snapshot,
            new QuizSubmission([new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null)]),
            new QuizGrade(0, 1, [new QuestionGrade(fixture.QuestionId, false)]));

        var report = await fixture.Analytics.GetReport(fixture.Quiz.Id);
        var choice = report.Questions[0].Choices!.Single(item => item.ChoiceId == fixture.CorrectId);

        Assert.That(report.SubmittedAttempts, Is.EqualTo(1));
        Assert.That(choice.IsCorrect, Is.False);
        Assert.That(choice.Text, Is.EqualTo("4"));
    }

    [Test]
    public async Task GetReport_AfterIsCorrectChange_KeepsSnapshotKeyAndCurrentText()
    {
        var fixture = await SeedSingleChoiceQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null),
            isCorrect: true);

        await fixture.QuizService.Save(new QuizContent(
            fixture.Quiz.Id,
            "Арифметика",
            fixture.Quiz.Code,
            fixture.Time.UtcNow,
            fixture.Time.UtcNow,
            [
                new QuestionContent(
                    fixture.QuestionId,
                    "Обновлённый текст",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(fixture.CorrectId, "четыре", false),
                        new ChoiceContent(fixture.WrongId, "пять", true)
                    ])
            ]));

        var question = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0];

        Assert.That(question.Prompt, Is.EqualTo("Обновлённый текст"));
        Assert.That(question.CorrectCount, Is.EqualTo(1));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.CorrectId).Text, Is.EqualTo("четыре"));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.CorrectId).IsCorrect, Is.True);
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.WrongId).IsCorrect, Is.False);
    }

    [Test]
    public async Task GetReport_AfterTypeChange_KeepsSnapshotBreakdown()
    {
        var fixture = await SeedSingleChoiceQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null),
            isCorrect: true);

        await fixture.QuizService.Save(new QuizContent(
            fixture.Quiz.Id,
            "Арифметика",
            fixture.Quiz.Code,
            fixture.Time.UtcNow,
            fixture.Time.UtcNow,
            [
                new QuestionContent(
                    fixture.QuestionId,
                    "Теперь открытый",
                    QuestionType.OpenText,
                    "4",
                    [])
            ]));

        var question = (await fixture.Analytics.GetReport(fixture.Quiz.Id)).Questions[0];

        Assert.That(question.Prompt, Is.EqualTo("Теперь открытый"));
        Assert.That(question.Type, Is.EqualTo(QuizTakingService.SingleChoiceType));
        Assert.That(question.Choices, Is.Not.Null);
        Assert.That(question.OpenText, Is.Null);
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.CorrectId).Count, Is.EqualTo(1));
    }

    [Test]
    public async Task GetReport_NullJsonArrays_SkipAttemptWithoutPartialMutation()
    {
        var fixture = await SeedSingleChoiceQuiz();
        await AddSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null),
            isCorrect: true);

        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(2),
            mutateSnapshot: node => node["questions"] = null);
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(3),
            mutateSubmission: node => node["answers"] = null);
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(4),
            mutateGrade: node => node["questions"] = null);
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(5),
            mutateSnapshot: node => node["questions"]![0]!["choices"] = null);
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(6),
            mutateSnapshot: node => ((JsonArray)node["questions"]!).Insert(0, (JsonNode?)null));
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(7),
            mutateSubmission: node => ((JsonArray)node["answers"]!).Add((JsonNode?)null));
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(8),
            mutateGrade: node => ((JsonArray)node["questions"]!).Add((JsonNode?)null));
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(9),
            mutateSnapshot: node => ((JsonArray)node["questions"]![0]!["choices"]!).Add((JsonNode?)null));

        var report = await fixture.Analytics.GetReport(fixture.Quiz.Id);
        var question = report.Questions[0];

        Assert.That(report.SubmittedAttempts, Is.EqualTo(1));
        Assert.That(question.SeenCount, Is.EqualTo(1));
        Assert.That(question.CorrectCount, Is.EqualTo(1));
        Assert.That(question.Choices!.Single(choice => choice.ChoiceId == fixture.CorrectId).Count, Is.EqualTo(1));
    }

    [Test]
    public async Task GetImage_SnapshotFallback_ReadsOnlySnapshotJson()
    {
        var image = QuizImage.Create(TestImages.TinyPng, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        var fixture = await SeedSingleChoiceQuiz();
        fixture.Images.Seed(image);

        var snapshot = QuizSnapshotBuilder.FromQuiz(fixture.Quiz);
        snapshot = snapshot with
        {
            Questions = [snapshot.Questions[0] with { ImageId = image.Id }]
        };
        await AddMalformedSubmitted(
            fixture,
            fixture.Time.UtcNow.AddMinutes(1),
            mutateSubmission: node => node["answers"] = null,
            snapshotOverride: snapshot);

        var data = await fixture.Analytics.GetImage(fixture.Quiz.Id, image.Id);

        Assert.That(data.Id, Is.EqualTo(image.Id));
        Assert.That(data.Data, Is.EqualTo(TestImages.TinyPng));
    }

    [Test]
    public async Task GetReport_MissingQuizWithoutAttempts_Throws()
    {
        var analytics = new QuizAnalyticsService(
            new FakeQuizRepository(),
            new FakeQuizAttemptRepository(),
            new FakeQuizImageRepository());

        var ex = Assert.ThrowsAsync<QuizNotFoundException>(() => analytics.GetReport(Guid.NewGuid()));
        Assert.That(ex!.Message, Does.Contain("не найден"));
    }

    private static async Task<AnalyticsFixture> SeedSingleChoiceQuiz()
    {
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        return await SeedQuiz(
            "Арифметика",
            [
                new QuestionContent(
                    questionId,
                    "Сколько будет 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(wrongId, "5", false)
                    ])
            ],
            questionId,
            correctId,
            wrongId);
    }

    private static Task<AnalyticsFixture> SeedMultipleChoiceQuiz()
    {
        var questionId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var wrong = Guid.NewGuid();
        return SeedQuiz(
            "Гласные",
            [
                new QuestionContent(
                    questionId,
                    "Какие гласные?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(first, "A", true),
                        new ChoiceContent(second, "E", true),
                        new ChoiceContent(wrong, "B", false)
                    ])
            ],
            questionId,
            first,
            wrong,
            second);
    }

    private static Task<AnalyticsFixture> SeedOpenTextQuiz()
    {
        var questionId = Guid.NewGuid();
        return SeedQuiz(
            "Столица",
            [
                new QuestionContent(questionId, "Столица Франции?", QuestionType.OpenText, "Paris", [])
            ],
            questionId,
            Guid.Empty,
            Guid.Empty);
    }

    private static Task<AnalyticsFixture> SeedMatchingQuiz()
    {
        var questionId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        return SeedQuiz(
            "Пары",
            [
                new QuestionContent(
                    questionId,
                    "Соотнесите",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new ChoiceContent(first, "A", false, "1"),
                        new ChoiceContent(second, "B", false, "2")
                    ])
            ],
            questionId,
            first,
            Guid.Empty,
            second);
    }

    private static Task<AnalyticsFixture> SeedOrderQuiz()
    {
        var questionId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        return SeedQuiz(
            "Порядок",
            [
                new QuestionContent(
                    questionId,
                    "Шаги",
                    QuestionType.Order,
                    string.Empty,
                    [
                        new ChoiceContent(first, "Шаг 1", false),
                        new ChoiceContent(second, "Шаг 2", false)
                    ])
            ],
            questionId,
            first,
            Guid.Empty,
            second);
    }

    private static async Task<AnalyticsFixture> SeedQuiz(
        string title,
        IReadOnlyList<QuestionContent> questions,
        Guid questionId,
        Guid correctId,
        Guid wrongId,
        Guid secondCorrectId = default)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var images = new FakeQuizImageRepository();
        var quizService = new QuizService(
            repository,
            images,
            new FakeMarkScaleRepository(),
            new FakeNewQuizDefaultsStore(),
            time);
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        await quizService.Save(new QuizContent(
            id,
            title,
            existing.Code,
            time.UtcNow,
            time.UtcNow,
            questions));
        var quiz = await repository.GetById(id) ?? throw new InvalidOperationException();
        return new AnalyticsFixture(
            quiz,
            quizService,
            attempts,
            images,
            new QuizAnalyticsService(repository, attempts, images),
            time,
            questionId,
            correctId,
            wrongId,
            secondCorrectId);
    }

    private static async Task AddOpened(AnalyticsFixture fixture, DateTimeOffset at)
    {
        await fixture.Attempts.Add(QuizAttempt.Open(fixture.Quiz.Id, "Hidden Student", at));
    }

    private static Task AddSubmitted(
        AnalyticsFixture fixture,
        DateTimeOffset at,
        SubmittedAnswer answer,
        bool isCorrect)
    {
        var snapshot = QuizSnapshotBuilder.FromQuiz(fixture.Quiz);
        var submission = new QuizSubmission([answer]);
        var grade = new QuizGrade(
            isCorrect ? 1 : 0,
            1,
            [new QuestionGrade(answer.QuestionId, isCorrect)]);
        return AddSubmittedSnapshot(fixture, at, snapshot, submission, grade);
    }

    private static async Task AddMalformedSubmitted(
        AnalyticsFixture fixture,
        DateTimeOffset at,
        Action<JsonObject>? mutateSnapshot = null,
        Action<JsonObject>? mutateSubmission = null,
        Action<JsonObject>? mutateGrade = null,
        QuizSnapshot? snapshotOverride = null)
    {
        var snapshot = snapshotOverride ?? QuizSnapshotBuilder.FromQuiz(fixture.Quiz);
        var submission = new QuizSubmission([
            new SubmittedAnswer(fixture.QuestionId, [fixture.CorrectId], null)
        ]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(fixture.QuestionId, true)]);
        var snapshotJson = MutateJson(
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            mutateSnapshot);
        var answersJson = MutateJson(
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            mutateSubmission);
        var gradeJson = MutateJson(
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            mutateGrade);

        var attempt = QuizAttempt.Open(fixture.Quiz.Id, "Hidden Student", at);
        attempt.Submit(1, 1, answersJson, gradeJson, snapshotJson, at);
        await fixture.Attempts.Add(attempt);
    }

    private static string MutateJson(string json, Action<JsonObject>? mutate)
    {
        if (mutate is null)
        {
            return json;
        }

        var node = JsonNode.Parse(json) as JsonObject
            ?? throw new InvalidOperationException("Expected a JSON object.");
        mutate(node);
        return node.ToJsonString();
    }

    private static async Task AddSubmittedSnapshot(
        AnalyticsFixture fixture,
        DateTimeOffset at,
        QuizSnapshot snapshot,
        QuizSubmission submission,
        QuizGrade grade)
    {
        var attempt = QuizAttempt.Open(fixture.Quiz.Id, "Hidden Student", at);
        attempt.Submit(
            grade.Correct,
            grade.Total,
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            at);
        await fixture.Attempts.Add(attempt);
    }

    private sealed record AnalyticsFixture(
        QuizAggregate Quiz,
        QuizService QuizService,
        FakeQuizAttemptRepository Attempts,
        FakeQuizImageRepository Images,
        QuizAnalyticsService Analytics,
        StubTimeProvider Time,
        Guid QuestionId,
        Guid CorrectId,
        Guid WrongId,
        Guid SecondCorrectId);
}
