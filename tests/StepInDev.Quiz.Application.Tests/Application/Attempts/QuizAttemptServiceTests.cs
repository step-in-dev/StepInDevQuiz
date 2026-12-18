using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptServiceTests
{
    [Test]
    public async Task CreateAndSubmit_PersistsAnswersAndSnapshot()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Arithmetic",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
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

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(
            content.Code,
            new CreateAttemptRequest("Иван Иванов"));

        var document = await host.Taking.GetStudentDocument(content.Code, created.AttemptId);
        Assert.That(document.Title, Is.EqualTo("Arithmetic"));

        var grade = await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, [correctId], null)],
                created.AttemptId));

        Assert.That(grade.Correct, Is.EqualTo(1));

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].FullName, Is.EqualTo("Иван Иванов"));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].Total, Is.EqualTo(1));

        var detail = await host.AttemptService.GetDetail(listed[0].Id);
        Assert.That(detail.AnswersJson, Is.Not.Null.And.Not.Empty);
        Assert.That(detail.GradeJson, Is.Not.Null.And.Not.Empty);
        Assert.That(detail.QuizSnapshotJson, Does.Contain("Arithmetic"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain("isCorrect"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain(questionId.ToString()));
    }

    [Test]
    public async Task CreateAttempt_RejectsFullNameOverLimit()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var tooLong = new string('А', QuizAttemptLimits.FullNameMaxLength + 1);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest(tooLong)));

        var atLimit = new string('А', QuizAttemptLimits.FullNameMaxLength);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest(atLimit));
        Assert.That(created.AttemptId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task CreateAttempt_PersistsClientIpAddress()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        await host.AttemptService.CreateAttempt(
            content.Code,
            new CreateAttemptRequest("Ann"),
            clientIpAddress: "192.168.1.42");

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("192.168.1.42"));
        Assert.That(listed[0].Correct, Is.Null);
    }

    [Test]
    public async Task CreateAttempt_OversizedClientIp_PersistsWithoutIp()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var oversized = new string('1', QuizAttemptLimits.ClientIpAddressMaxLength + 1);
        await host.AttemptService.CreateAttempt(
            content.Code,
            new CreateAttemptRequest("Ann"),
            clientIpAddress: oversized);

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].ClientIpAddress, Is.Null);
    }

    [Test]
    public async Task Grade_RejectsAnswerTextOverLimit()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await host.QuizService.GetById(quizId);
        var tooLong = new string('x', QuizAttemptLimits.AnswerTextMaxLength + 1);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.Grade(
                content.Code,
                new QuizSubmission([new SubmittedAnswer(questionId, null, tooLong)])));

        var atLimit = new string('x', QuizAttemptLimits.AnswerTextMaxLength);
        var grade = await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, atLimit)]));
        Assert.That(grade.Correct, Is.EqualTo(0));
    }

    [Test]
    public async Task Grade_RejectsWhitespacePaddedAnswerOverRawLimit()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        // Trimmed content fits the limit, but raw length does not — must reject (not persist padding).
        var padded = new string(' ', 1_000) + new string('x', QuizAttemptLimits.AnswerTextMaxLength);
        Assert.That(padded.Trim().Length, Is.EqualTo(QuizAttemptLimits.AnswerTextMaxLength));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.Grade(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, padded)],
                    created.AttemptId)));

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
    }

    [Test]
    public async Task Grade_RejectsTooManyAnswers()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await host.QuizService.GetById(quizId);
        var answers = Enumerable
            .Range(0, QuizAttemptLimits.MaxQuestionsPerQuiz + 1)
            .Select(_ => new SubmittedAnswer(Guid.NewGuid(), null, "x"))
            .ToList();

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.Grade(content.Code, new QuizSubmission(answers)));
    }

    [Test]
    public async Task Grade_RejectsTooManyChoiceIds()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Choice",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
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

        var content = await host.QuizService.GetById(quizId);
        var choiceIds = Enumerable
            .Range(0, QuizAttemptLimits.MaxChoicesPerQuestion + 1)
            .Select(_ => Guid.NewGuid())
            .ToList();

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.Grade(
                content.Code,
                new QuizSubmission([new SubmittedAnswer(questionId, choiceIds, null)])));
    }

    [Test]
    public async Task Grade_AcceptsAnswerCountAtMaxQuestionsPerQuiz()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await host.QuizService.GetById(quizId);
        var answers = Enumerable
            .Range(0, QuizAttemptLimits.MaxQuestionsPerQuiz)
            .Select(i => new SubmittedAnswer(
                i == 0 ? questionId : Guid.NewGuid(),
                null,
                i == 0 ? "Paris" : "x"))
            .ToList();

        var grade = await host.Taking.Grade(content.Code, new QuizSubmission(answers));
        Assert.That(grade.Correct, Is.EqualTo(1));
    }

    [Test]
    public async Task Grade_AcceptsChoiceIdsCountAtMaxChoicesPerQuestion()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Choice",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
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

        var content = await host.QuizService.GetById(quizId);
        var choiceIds = Enumerable
            .Range(0, QuizAttemptLimits.MaxChoicesPerQuestion)
            .Select(i => i == 0 ? correctId : Guid.NewGuid())
            .ToList();

        // Shape is accepted; grading still fails because single-choice expects exactly one id.
        var grade = await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, choiceIds, null)]));
        Assert.That(grade.Correct, Is.EqualTo(0));
    }

    [Test]
    public async Task Grade_PersistsTrimmedAnswerText()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "  Paris  ")],
                created.AttemptId));

        var detail = await host.AttemptService.GetDetail(created.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("  Paris  "));
    }

    [Test]
    public async Task Grade_PersistsFocusLossCount()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId,
                FocusLossCount: 3));

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(3));

        var detail = await host.AttemptService.GetDetail(created.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"focusLossCount\":3"));
    }

    [Test]
    public async Task Grade_PersistsClientIpAddress()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        var opened = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(opened[0].ClientIpAddress, Is.Null);

        await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId),
            clientIpAddress: "192.168.1.42");

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("192.168.1.42"));
    }

    [Test]
    public async Task Grade_OmitsClientIpAddress_WhenNotProvided()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId));

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed[0].ClientIpAddress, Is.Null);
    }

    [Test]
    public async Task Grade_OversizedClientIpAddress_PersistsWithoutIp()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        var oversized = new string('1', QuizAttemptLimits.ClientIpAddressMaxLength + 1);

        var grade = await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId),
            clientIpAddress: oversized);

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].ClientIpAddress, Is.Null);
    }

    [Test]
    public async Task Grade_StripsScopedIPv6SuffixBeforePersist()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId),
            clientIpAddress: "fe80::1%eth0");

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("fe80::1"));
    }

    [Test]
    public async Task Grade_RejectsNegativeFocusLossCount()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.Grade(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, "Paris")],
                    created.AttemptId,
                    FocusLossCount: -1)));
    }

    [Test]
    public async Task Grade_ClampsFocusLossCountToMax()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId,
                FocusLossCount: QuizAttemptLimits.MaxFocusLossCount + 50));

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(QuizAttemptLimits.MaxFocusLossCount));
    }

    [Test]
    public async Task SubmitTwice_ThrowsConflict()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, null, "Paris")],
            created.AttemptId);

        await host.Taking.Grade(content.Code, submission);

        Assert.ThrowsAsync<QuizAttemptConflictException>(() => host.Taking.Grade(content.Code, submission));
    }

    [Test]
    public async Task TrackingOff_DoesNotPersistAttempts()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await host.QuizService.GetById(quizId);
        var grade = await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(await host.Attempts.ListByQuizId(quizId), Is.Empty);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann")));
    }

    [Test]
    public async Task PracticeMode_AllowsRepeatedGradingWithoutPersisting()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Practice",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await host.QuizService.GetById(quizId);
        var wrong = await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Lyon")]));
        var right = await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")]));

        Assert.That(wrong.Correct, Is.EqualTo(0));
        Assert.That(right.Correct, Is.EqualTo(1));
        Assert.That(await host.Attempts.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task ControlMode_ExposesCollectionAndTimeLimit()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Control,
            TimeLimitMinutes: 12));

        var content = await host.QuizService.GetById(quizId);
        var settings = await host.AttemptService.GetTakingSettings(content.Code);
        Assert.That(settings.CollectStudentInfo, Is.True);
        Assert.That(settings.TimeLimitMinutes, Is.EqualTo(12));

        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        Assert.That(created.AttemptId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task DeleteAttempt_RemovesSingleAttempt()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var first = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        var second = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Bob"));

        await host.AttemptService.DeleteAttempt(first.AttemptId);

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Id, Is.EqualTo(second.AttemptId));
    }

    [Test]
    public async Task DeleteByQuizId_RemovesAllAttempts()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Bob"));

        await host.AttemptService.DeleteByQuizId(quizId);

        Assert.That(await host.AttemptService.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task Grade_AfterAttemptDeleted_RecreatesWithFullNameAndSameId()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await host.AttemptService.DeleteAttempt(created.AttemptId);

        var grade = await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId,
                "Ann"),
            clientIpAddress: "10.0.0.8");

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Id, Is.EqualTo(created.AttemptId));
        Assert.That(listed[0].FullName, Is.EqualTo("Ann"));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));

        Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            host.Taking.Grade(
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
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await host.AttemptService.DeleteAttempt(created.AttemptId);

        // Both submits observe a missing attempt (race before either insert commits).
        host.Attempts.HideExistingForGet = true;
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, null, "Paris")],
            created.AttemptId,
            "Ann");

        var grade = await host.Taking.Grade(content.Code, submission);
        Assert.That(grade.Correct, Is.EqualTo(1));

        Assert.ThrowsAsync<QuizAttemptConflictException>(() => host.Taking.Grade(content.Code, submission));
    }

    [Test]
    public async Task Grade_AfterAttemptDeleted_WithoutFullName_ThrowsWhenCollectionOn()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await host.AttemptService.DeleteAttempt(created.AttemptId);

        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.Grade(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, "Paris")],
                    created.AttemptId)));
    }

    [Test]
    public async Task Submit_AfterCollectionTurnedOff_StillCompletesOpenAttempt()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));

        await host.QuizService.Save(content with { Mode = QuizMode.Practice });

        var grade = await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId));

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
    }
}
