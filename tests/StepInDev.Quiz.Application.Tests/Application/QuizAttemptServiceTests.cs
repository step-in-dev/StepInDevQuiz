using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptServiceTests
{
    [Test]
    public async Task CreateAndSubmit_PersistsAnswersAndSnapshot()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Arithmetic",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "2+2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(wrongId, "5", false)
                    ])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(
            content.Code,
            new CreateAttemptRequest("Иван Иванов"));

        var document = await taking.GetStudentDocument(content.Code, created.AttemptId);
        Assert.That(document.Title, Is.EqualTo("Arithmetic"));

        var grade = await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, [correctId], null)],
                created.AttemptId));

        Assert.That(grade.Correct, Is.EqualTo(1));

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].FullName, Is.EqualTo("Иван Иванов"));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].Total, Is.EqualTo(1));

        var detail = await attemptService.GetDetail(listed[0].Id);
        Assert.That(detail.AnswersJson, Is.Not.Null.And.Not.Empty);
        Assert.That(detail.GradeJson, Is.Not.Null.And.Not.Empty);
        Assert.That(detail.QuizSnapshotJson, Does.Contain("Arithmetic"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain("isCorrect"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain(questionId.ToString()));
    }

    [Test]
    public async Task CreateAttempt_RejectsFullNameOverLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var tooLong = new string('А', QuizAttemptLimits.FullNameMaxLength + 1);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attemptService.CreateAttempt(content.Code, new CreateAttemptRequest(tooLong)));

        var atLimit = new string('А', QuizAttemptLimits.FullNameMaxLength);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest(atLimit));
        Assert.That(created.AttemptId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task CreateAttempt_PersistsClientIpAddress()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        await attemptService.CreateAttempt(
            content.Code,
            new CreateAttemptRequest("Ann"),
            clientIpAddress: "192.168.1.42");

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("192.168.1.42"));
        Assert.That(listed[0].Correct, Is.Null);
    }

    [Test]
    public async Task CreateAttempt_OversizedClientIp_PersistsWithoutIp()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var oversized = new string('1', QuizAttemptLimits.ClientIpAddressMaxLength + 1);
        await attemptService.CreateAttempt(
            content.Code,
            new CreateAttemptRequest("Ann"),
            clientIpAddress: oversized);

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].ClientIpAddress, Is.Null);
    }

    [Test]
    public async Task Grade_RejectsAnswerTextOverLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var tooLong = new string('x', QuizAttemptLimits.AnswerTextMaxLength + 1);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(
                content.Code,
                new QuizSubmission([new SubmittedAnswer(questionId, null, tooLong)])));

        var atLimit = new string('x', QuizAttemptLimits.AnswerTextMaxLength);
        var grade = await taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, atLimit)]));
        Assert.That(grade.Correct, Is.EqualTo(0));
    }

    [Test]
    public async Task Grade_RejectsWhitespacePaddedAnswerOverRawLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        // Trimmed content fits the limit, but raw length does not — must reject (not persist padding).
        var padded = new string(' ', 1_000) + new string('x', QuizAttemptLimits.AnswerTextMaxLength);
        Assert.That(padded.Trim().Length, Is.EqualTo(QuizAttemptLimits.AnswerTextMaxLength));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, padded)],
                    created.AttemptId)));

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
    }

    [Test]
    public async Task Grade_RejectsTooManyAnswers()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var answers = Enumerable
            .Range(0, QuizAttemptLimits.MaxQuestionsPerQuiz + 1)
            .Select(_ => new SubmittedAnswer(Guid.NewGuid(), null, "x"))
            .ToList();

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(content.Code, new QuizSubmission(answers)));
    }

    [Test]
    public async Task Grade_RejectsTooManyChoiceIds()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Choice",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Pick?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "A", true),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var choiceIds = Enumerable
            .Range(0, QuizAttemptLimits.MaxChoicesPerQuestion + 1)
            .Select(_ => Guid.NewGuid())
            .ToList();

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(
                content.Code,
                new QuizSubmission([new SubmittedAnswer(questionId, choiceIds, null)])));
    }

    [Test]
    public async Task Grade_AcceptsAnswerCountAtMaxQuestionsPerQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var answers = Enumerable
            .Range(0, QuizAttemptLimits.MaxQuestionsPerQuiz)
            .Select(i => new SubmittedAnswer(
                i == 0 ? questionId : Guid.NewGuid(),
                null,
                i == 0 ? "Paris" : "x"))
            .ToList();

        var grade = await taking.Grade(content.Code, new QuizSubmission(answers));
        Assert.That(grade.Correct, Is.EqualTo(1));
    }

    [Test]
    public async Task Grade_AcceptsChoiceIdsCountAtMaxChoicesPerQuestion()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Choice",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Pick?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "A", true),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var choiceIds = Enumerable
            .Range(0, QuizAttemptLimits.MaxChoicesPerQuestion)
            .Select(i => i == 0 ? correctId : Guid.NewGuid())
            .ToList();

        // Shape is accepted; grading still fails because single-choice expects exactly one id.
        var grade = await taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, choiceIds, null)]));
        Assert.That(grade.Correct, Is.EqualTo(0));
    }

    [Test]
    public async Task Grade_PersistsTrimmedAnswerText()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "  Paris  ")],
                created.AttemptId));

        var detail = await attemptService.GetDetail(created.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("  Paris  "));
    }

    [Test]
    public async Task Grade_PersistsFocusLossCount()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId,
                FocusLossCount: 3));

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(3));

        var detail = await attemptService.GetDetail(created.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"focusLossCount\":3"));
    }

    [Test]
    public async Task Grade_PersistsClientIpAddress()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        var opened = await attemptService.ListByQuizId(quizId);
        Assert.That(opened[0].ClientIpAddress, Is.Null);

        await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId),
            clientIpAddress: "192.168.1.42");

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("192.168.1.42"));
    }

    [Test]
    public async Task Grade_OmitsClientIpAddress_WhenNotProvided()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId));

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed[0].ClientIpAddress, Is.Null);
    }

    [Test]
    public async Task Grade_OversizedClientIpAddress_PersistsWithoutIp()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        var oversized = new string('1', QuizAttemptLimits.ClientIpAddressMaxLength + 1);

        var grade = await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId),
            clientIpAddress: oversized);

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].ClientIpAddress, Is.Null);
    }

    [Test]
    public async Task Grade_StripsScopedIPv6SuffixBeforePersist()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId),
            clientIpAddress: "fe80::1%eth0");

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("fe80::1"));
    }

    [Test]
    public async Task Grade_RejectsNegativeFocusLossCount()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, "Paris")],
                    created.AttemptId,
                    FocusLossCount: -1)));
    }

    [Test]
    public async Task Grade_ClampsFocusLossCountToMax()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId,
                FocusLossCount: QuizAttemptLimits.MaxFocusLossCount + 50));

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(QuizAttemptLimits.MaxFocusLossCount));
    }

    [Test]
    public async Task SubmitTwice_ThrowsConflict()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, null, "Paris")],
            created.AttemptId);

        await taking.Grade(content.Code, submission);

        Assert.ThrowsAsync<QuizAttemptConflictException>(() => taking.Grade(content.Code, submission));
    }

    [Test]
    public async Task TrackingOff_DoesNotPersistAttempts()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var grade = await taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(await attempts.ListByQuizId(quizId), Is.Empty);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann")));
    }

    [Test]
    public async Task PracticeMode_AllowsRepeatedGradingWithoutPersisting()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Practice",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var wrong = await taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Lyon")]));
        var right = await taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")]));

        Assert.That(wrong.Correct, Is.EqualTo(0));
        Assert.That(right.Correct, Is.EqualTo(1));
        Assert.That(await attempts.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task ControlMode_ExposesCollectionAndTimeLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Control,
            TimeLimitMinutes: 12));

        var content = await quizService.GetById(quizId);
        var settings = await attemptService.GetTakingSettings(content.Code);
        Assert.That(settings.CollectStudentInfo, Is.True);
        Assert.That(settings.TimeLimitMinutes, Is.EqualTo(12));

        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        Assert.That(created.AttemptId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task DeleteAttempt_RemovesSingleAttempt()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var first = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        var second = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Bob"));

        await attemptService.DeleteAttempt(first.AttemptId);

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Id, Is.EqualTo(second.AttemptId));
    }

    [Test]
    public async Task DeleteByQuizId_RemovesAllAttempts()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Bob"));

        await attemptService.DeleteByQuizId(quizId);

        Assert.That(await attemptService.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task Grade_AfterAttemptDeleted_RecreatesWithFullNameAndSameId()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await attemptService.DeleteAttempt(created.AttemptId);

        var grade = await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId,
                "Ann"),
            clientIpAddress: "10.0.0.8");

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Id, Is.EqualTo(created.AttemptId));
        Assert.That(listed[0].FullName, Is.EqualTo("Ann"));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));

        Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            taking.Grade(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, "Paris")],
                    created.AttemptId,
                    "Ann"),
                clientIpAddress: "10.0.0.8"));
    }

    [Test]
    public async Task Grade_ConcurrentRecreateForSameAttemptId_SecondThrowsConflict()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await attemptService.DeleteAttempt(created.AttemptId);

        // Both submits observe a missing attempt (race before either insert commits).
        attempts.HideExistingForGet = true;
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, null, "Paris")],
            created.AttemptId,
            "Ann");

        var grade = await taking.Grade(content.Code, submission);
        Assert.That(grade.Correct, Is.EqualTo(1));

        Assert.ThrowsAsync<QuizAttemptConflictException>(() => taking.Grade(content.Code, submission));
    }

    [Test]
    public async Task Grade_AfterAttemptDeleted_WithoutFullName_ThrowsWhenCollectionOn()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await attemptService.DeleteAttempt(created.AttemptId);

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, "Paris")],
                    created.AttemptId)));
    }

    [Test]
    public async Task Submit_AfterCollectionTurnedOff_StillCompletesOpenAttempt()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();

        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await quizService.Save(content with { Mode = QuizMode.Practice });

        var grade = await taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId));

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
    }

    [Test]
    public async Task SaveProgress_PersistsTrimmedAnswersSnapshotScoreAndFocusLoss()
    {
        var fixture = await CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "  Paris  ")],
                fixture.AttemptId,
                FocusLossCount: 4));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].SubmittedAt, Is.Null);
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].Total, Is.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(4));
        Assert.That(listed[0].ClientIpAddress, Is.Null);
        Assert.That(listed[0].ProgressUpdatedAt, Is.Not.Null);

        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("  Paris  "));
        Assert.That(detail.AnswersJson, Does.Contain("\"focusLossCount\":4"));
        Assert.That(detail.GradeJson, Does.Contain("\"correct\":1"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain("Open"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain(fixture.QuestionId.ToString()));
    }

    [Test]
    public async Task SaveProgress_PersistsClientIpAddress()
    {
        var fixture = await CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "192.168.1.42");

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("192.168.1.42"));
    }

    [Test]
    public async Task SaveProgress_SecondSave_UpdatesClientIpAddress()
    {
        var fixture = await CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Lyon")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.1");
        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.2");

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.2"));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
    }

    [Test]
    public async Task SaveProgress_MissingIp_KeepsExisting()
    {
        var fixture = await CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.8");
        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public async Task SaveProgress_OversizedClientIp_LeavesExisting()
    {
        var fixture = await CreateControlOpenText();
        var oversized = new string('1', QuizAttemptLimits.ClientIpAddressMaxLength + 1);

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.8");
        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: oversized);

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public async Task SaveProgress_Unanswered_PersistsZeroScore()
    {
        var fixture = await CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission([], fixture.AttemptId));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].Correct, Is.EqualTo(0));
        Assert.That(listed[0].Total, Is.EqualTo(1));
    }

    [Test]
    public async Task SaveProgress_SecondSave_UpdatesAnswersAndScore()
    {
        var fixture = await CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Lyon")],
                fixture.AttemptId,
                FocusLossCount: 1));

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                FocusLossCount: 2));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(2));

        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("Lyon"));
    }

    [Test]
    public async Task SaveProgress_AfterSubmit_ThrowsConflict()
    {
        var fixture = await CreateControlOpenText();
        var submission = new QuizSubmission(
            [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
            fixture.AttemptId);

        await fixture.Taking.Grade(fixture.Code, submission);

        Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            fixture.Taking.SaveProgress(fixture.Code, submission));
    }

    [Test]
    public async Task SaveProgress_MissingAttempt_ThrowsInvalid()
    {
        var fixture = await CreateControlOpenText();
        await fixture.Attempts.DeleteAttempt(fixture.AttemptId);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            fixture.Taking.SaveProgress(
                fixture.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                    fixture.AttemptId,
                    "Ann")));

        Assert.That(ex!.Message, Is.EqualTo("Попытка не найдена."));
        Assert.That(await fixture.Attempts.ListByQuizId(fixture.QuizId), Is.Empty);
    }

    [Test]
    public async Task SaveProgress_WithoutAttemptId_ThrowsInvalid()
    {
        var fixture = await CreateControlOpenText();

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            fixture.Taking.SaveProgress(
                fixture.Code,
                new QuizSubmission([new SubmittedAnswer(fixture.QuestionId, null, "Paris")])));

        Assert.That(ex!.Message, Is.EqualTo("Нужна попытка с ФИО."));
        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].Correct, Is.Null);
    }

    [Test]
    public async Task SaveProgress_ForeignAttempt_ThrowsInvalid()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var firstQuestion = Guid.NewGuid();
        var firstId = await quizService.Create();
        await quizService.Save(new QuizContent(
            firstId,
            "First",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(firstQuestion, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));
        var first = await quizService.GetById(firstId);
        var created = await attemptService.CreateAttempt(first.Code, new CreateAttemptRequest("Ann"));

        var secondQuestion = Guid.NewGuid();
        var secondId = await quizService.Create();
        var secondExisting = await quizService.GetById(secondId);
        await quizService.Save(new QuizContent(
            secondId,
            "Second",
            secondExisting.Code,
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(secondQuestion, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));
        var second = await quizService.GetById(secondId);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.SaveProgress(
                second.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(secondQuestion, null, "Paris")],
                    created.AttemptId)));

        Assert.That(ex!.Message, Is.EqualTo("Попытка относится к другому тесту."));
    }

    [Test]
    public async Task SaveProgress_WhenSubmittedBetweenGetAndPersist_ThrowsConflict()
    {
        var fixture = await CreateControlOpenText();
        var progress = new QuizSubmission(
            [new SubmittedAnswer(fixture.QuestionId, null, "Lyon")],
            fixture.AttemptId);
        var submit = new QuizSubmission(
            [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
            fixture.AttemptId);

        fixture.Store.BeforeUpdateProgressIfOpened = () => fixture.Taking.Grade(fixture.Code, submit);

        Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            fixture.Taking.SaveProgress(fixture.Code, progress));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("Lyon"));
    }

    [Test]
    public async Task SaveProgress_PracticeMode_ThrowsInvalid()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Practice",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.SaveProgress(
                content.Code,
                new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")])));

        Assert.That(ex!.Message, Is.EqualTo("Нужна попытка с ФИО."));
        Assert.That(await attempts.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task SaveProgress_PracticeModeWithAttemptId_ThrowsInvalid()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), new QuizAttemptService(quizzes, attempts, time));

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Practice",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await quizService.GetById(quizId);
        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.SaveProgress(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, "Paris")],
                    Guid.NewGuid())));

        Assert.That(ex!.Message, Is.EqualTo("Сбор сведений об ученике для этого теста выключен."));
        Assert.That(await attempts.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task Grade_AfterSaveProgress_SubmitsAttempt()
    {
        var fixture = await CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                FocusLossCount: 2));

        var grade = await fixture.Taking.Grade(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                FocusLossCount: 2),
            clientIpAddress: "10.0.0.8");

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(2));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
        Assert.That(listed[0].SubmittedAt, Is.Not.Null);
    }

    private static async Task<ProgressFixture> CreateControlOpenText()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var quizService = new QuizService(quizzes, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var attemptService = new QuizAttemptService(quizzes, attempts, time);
        var taking = new QuizTakingService(quizzes, new FakeQuizImageRepository(), attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await quizService.Create();
        await quizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await quizService.GetById(quizId);
        var created = await attemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        return new ProgressFixture(
            taking,
            attemptService,
            attempts,
            content.Code,
            quizId,
            questionId,
            created.AttemptId);
    }

    private sealed record ProgressFixture(
        QuizTakingService Taking,
        QuizAttemptService Attempts,
        FakeQuizAttemptRepository Store,
        string Code,
        Guid QuizId,
        Guid QuestionId,
        Guid AttemptId);
}
