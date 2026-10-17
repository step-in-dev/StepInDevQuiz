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
        var takingPrefs = new FakeTakingPreferencesStore();
        await takingPrefs.Save(new TakingPreferences(CollectStudentInfo: true));

        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);
        var taking = new QuizTakingService(quizzes, attemptService);

        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Arithmetic",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(
                    questionId,
                    "2+2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceDraft(correctId, "4", true),
                        new ChoiceDraft(wrongId, "5", false)
                    ])
            ]));

        var draft = await drafts.GetById(quizId);
        var created = await attemptService.CreateAttempt(
            draft.Code,
            new CreateAttemptRequest("Иван Иванов"));

        var document = await taking.GetStudentDocument(draft.Code, created.AttemptId);
        Assert.That(document.Title, Is.EqualTo("Arithmetic"));

        var grade = await taking.Grade(
            draft.Code,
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
        var takingPrefs = new FakeTakingPreferencesStore();
        await takingPrefs.Save(new TakingPreferences(CollectStudentInfo: true));

        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var draft = await drafts.GetById(quizId);
        var tooLong = new string('А', QuizAttemptLimits.FullNameMaxLength + 1);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest(tooLong)));

        var atLimit = new string('А', QuizAttemptLimits.FullNameMaxLength);
        var created = await attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest(atLimit));
        Assert.That(created.AttemptId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task Grade_RejectsAnswerTextOverLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var takingPrefs = new FakeTakingPreferencesStore();
        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);
        var taking = new QuizTakingService(quizzes, attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var draft = await drafts.GetById(quizId);
        var tooLong = new string('x', QuizAttemptLimits.AnswerTextMaxLength + 1);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(
                draft.Code,
                new QuizSubmission([new SubmittedAnswer(questionId, null, tooLong)])));

        var atLimit = new string('x', QuizAttemptLimits.AnswerTextMaxLength);
        var grade = await taking.Grade(
            draft.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, atLimit)]));
        Assert.That(grade.Correct, Is.EqualTo(0));
    }

    [Test]
    public async Task Grade_RejectsWhitespacePaddedAnswerOverRawLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var takingPrefs = new FakeTakingPreferencesStore();
        await takingPrefs.Save(new TakingPreferences(CollectStudentInfo: true));

        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);
        var taking = new QuizTakingService(quizzes, attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var draft = await drafts.GetById(quizId);
        var created = await attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest("Ann"));

        // Trimmed content fits the limit, but raw length does not — must reject (not persist padding).
        var padded = new string(' ', 1_000) + new string('x', QuizAttemptLimits.AnswerTextMaxLength);
        Assert.That(padded.Trim().Length, Is.EqualTo(QuizAttemptLimits.AnswerTextMaxLength));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            taking.Grade(
                draft.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, padded)],
                    created.AttemptId)));

        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
    }

    [Test]
    public async Task Grade_PersistsTrimmedAnswerText()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var takingPrefs = new FakeTakingPreferencesStore();
        await takingPrefs.Save(new TakingPreferences(CollectStudentInfo: true));

        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);
        var taking = new QuizTakingService(quizzes, attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var draft = await drafts.GetById(quizId);
        var created = await attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest("Ann"));

        await taking.Grade(
            draft.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "  Paris  ")],
                created.AttemptId));

        var detail = await attemptService.GetDetail(created.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("  Paris  "));
    }

    [Test]
    public async Task SubmitTwice_ThrowsConflict()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var takingPrefs = new FakeTakingPreferencesStore();
        await takingPrefs.Save(new TakingPreferences(true));

        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);
        var taking = new QuizTakingService(quizzes, attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var draft = await drafts.GetById(quizId);
        var created = await attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest("Ann"));
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, null, "Paris")],
            created.AttemptId);

        await taking.Grade(draft.Code, submission);

        Assert.ThrowsAsync<QuizAttemptConflictException>(() => taking.Grade(draft.Code, submission));
    }

    [Test]
    public async Task TrackingOff_DoesNotPersistAttempts()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var takingPrefs = new FakeTakingPreferencesStore();
        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);
        var taking = new QuizTakingService(quizzes, attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var draft = await drafts.GetById(quizId);
        var grade = await taking.Grade(
            draft.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")]));

        Assert.That(grade.Correct, Is.EqualTo(1));
        Assert.That(await attempts.ListByQuizId(quizId), Is.Empty);
        Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest("Ann")));
    }

    [Test]
    public async Task QuizOverride_EnablesCollectionWhenGlobalOff()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var takingPrefs = new FakeTakingPreferencesStore();
        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            OverrideTakingSettings: true,
            CollectStudentInfo: true));

        var draft = await drafts.GetById(quizId);
        var settings = await attemptService.GetTakingSettings(draft.Code);
        Assert.That(settings.CollectStudentInfo, Is.True);

        var created = await attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest("Ann"));
        Assert.That(created.AttemptId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task Submit_AfterCollectionTurnedOff_StillCompletesOpenAttempt()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var attempts = new FakeQuizAttemptRepository();
        var takingPrefs = new FakeTakingPreferencesStore();
        await takingPrefs.Save(new TakingPreferences(CollectStudentInfo: true));

        var drafts = new QuizDraftService(quizzes, time);
        var attemptService = new QuizAttemptService(quizzes, attempts, takingPrefs, time);
        var taking = new QuizTakingService(quizzes, attemptService);

        var questionId = Guid.NewGuid();
        var quizId = await drafts.Create();
        await drafts.Save(new QuizDraft(
            quizId,
            "Open",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionDraft(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var draft = await drafts.GetById(quizId);
        var created = await attemptService.CreateAttempt(draft.Code, new CreateAttemptRequest("Ann"));

        await takingPrefs.Save(new TakingPreferences(CollectStudentInfo: false));

        var grade = await taking.Grade(
            draft.Code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Paris")],
                created.AttemptId));

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await attemptService.ListByQuizId(quizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
    }
}
