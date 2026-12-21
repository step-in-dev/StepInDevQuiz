using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class QuizAttemptTests
{
    private const string AnswersJson = """{"answers":[]}""";
    private const string GradeJson = """{"correct":1,"total":1,"questions":[]}""";
    private const string SnapshotJson =
        """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""";

    [Test]
    public void Open_LeavesProgressUpdatedAtNull()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);

        Assert.That(attempt.ProgressUpdatedAt, Is.Null);
        Assert.That(attempt.ClientIpAddress, Is.Null);
    }

    [Test]
    public void Open_StoresClientIpAddress()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            openedAt,
            clientIpAddress: "10.0.0.8");

        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));
        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(attempt.ProgressUpdatedAt, Is.Null);
    }

    [Test]
    public void SaveProgress_LeavesAttemptOpened()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);

        var progressUpdatedAt = openedAt.AddMinutes(2);
        attempt.SaveProgress(new QuizAttemptProgress(
            1,
            2,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            progressUpdatedAt,
            FocusLossCount: 3));

        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(attempt.SubmittedAt, Is.Null);
        Assert.That(attempt.ProgressUpdatedAt, Is.EqualTo(progressUpdatedAt));
        Assert.That(attempt.ClientIpAddress, Is.Null);
        Assert.That(attempt.Correct, Is.EqualTo(1));
        Assert.That(attempt.Total, Is.EqualTo(2));
        Assert.That(attempt.FocusLossCount, Is.EqualTo(3));
        Assert.That(attempt.AnswersJson, Is.EqualTo(AnswersJson));
        Assert.That(attempt.GradeJson, Is.EqualTo(GradeJson));
        Assert.That(attempt.QuizSnapshotJson, Is.EqualTo(SnapshotJson));
        Assert.That(attempt.OpenedAt, Is.EqualTo(openedAt));
    }

    [Test]
    public void SaveProgress_StoresClientIpAddress()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);

        attempt.SaveProgress(new QuizAttemptProgress(
            1,
            2,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            FocusLossCount: 1,
            ClientIpAddress: "10.0.0.8"));

        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));
        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Opened));
    }

    [Test]
    public void SaveProgress_BlankIpLeavesExisting()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);
        attempt.SaveProgress(new QuizAttemptProgress(
            0,
            1,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            ClientIpAddress: "10.0.0.8"));

        attempt.SaveProgress(new QuizAttemptProgress(
            1,
            1,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(2),
            ClientIpAddress: "  "));

        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public void Submit_AfterSaveProgress_MarksSubmitted()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var submittedAt = openedAt.AddMinutes(5);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);
        attempt.SaveProgress(new QuizAttemptProgress(
            0,
            1,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            FocusLossCount: 1));

        const string submittedAnswers = """{"answers":[{"questionId":"q"}]}""";
        const string submittedGrade = """{"correct":1,"total":1,"questions":[]}""";
        attempt.Submit(new QuizAttemptProgress(
            1,
            1,
            submittedAnswers,
            submittedGrade,
            SnapshotJson,
            submittedAt,
            FocusLossCount: 2,
            ClientIpAddress: "192.168.1.10"));

        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(attempt.SubmittedAt, Is.EqualTo(submittedAt));
        Assert.That(attempt.ProgressUpdatedAt, Is.EqualTo(submittedAt));
        Assert.That(attempt.Correct, Is.EqualTo(1));
        Assert.That(attempt.Total, Is.EqualTo(1));
        Assert.That(attempt.FocusLossCount, Is.EqualTo(2));
        Assert.That(attempt.AnswersJson, Is.EqualTo(submittedAnswers));
        Assert.That(attempt.ClientIpAddress, Is.EqualTo("192.168.1.10"));
    }

    [Test]
    public void SaveProgress_AfterSubmit_Throws()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);
        attempt.Submit(new QuizAttemptProgress(1, 1, AnswersJson, GradeJson, SnapshotJson, openedAt.AddMinutes(1)));

        var ex = Assert.Throws<InvalidOperationException>(() =>
            attempt.SaveProgress(new QuizAttemptProgress(0, 1, AnswersJson, GradeJson, SnapshotJson, openedAt.AddMinutes(2))));

        Assert.That(ex!.Message, Is.EqualTo("Попытка уже отправлена."));
        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(attempt.Correct, Is.EqualTo(1));
    }

    [Test]
    public void Open_StoresQuestionProgress()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            openedAt,
            currentQuestion: 1,
            questionCount: 12);

        Assert.That(attempt.CurrentQuestion, Is.EqualTo(1));
        Assert.That(attempt.QuestionCount, Is.EqualTo(12));
    }

    [Test]
    public void Open_WithoutQuestionProgress_LeavesNull()
    {
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));

        Assert.That(attempt.CurrentQuestion, Is.Null);
        Assert.That(attempt.QuestionCount, Is.Null);
    }

    [TestCase(0, 12)]
    [TestCase(-1, 12)]
    [TestCase(1, 0)]
    [TestCase(1, -1)]
    [TestCase(13, 12)]
    public void Open_RejectsOutOfRangeQuestionProgress(int currentQuestion, int questionCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            QuizAttempt.Open(
                Guid.NewGuid(),
                "Ann",
                new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero),
                currentQuestion: currentQuestion,
                questionCount: questionCount));
    }

    [Test]
    public void SaveProgress_UpdatesQuestionProgress()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            openedAt,
            currentQuestion: 1,
            questionCount: 12);

        attempt.SaveProgress(new QuizAttemptProgress(
            0,
            12,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            CurrentQuestion: 7,
            QuestionCount: 12));

        Assert.That(attempt.CurrentQuestion, Is.EqualTo(7));
        Assert.That(attempt.QuestionCount, Is.EqualTo(12));
    }

    [Test]
    public void SaveProgress_OmittingCurrentQuestion_PreservesExisting()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            openedAt,
            currentQuestion: 3,
            questionCount: 10);

        attempt.SaveProgress(new QuizAttemptProgress(
            1,
            10,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            QuestionCount: 10));

        Assert.That(attempt.CurrentQuestion, Is.EqualTo(3));
        Assert.That(attempt.QuestionCount, Is.EqualTo(10));
    }

    [Test]
    public void SaveProgress_ClampsCurrentQuestionToQuestionCount()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            openedAt,
            currentQuestion: 1,
            questionCount: 12);

        attempt.SaveProgress(new QuizAttemptProgress(
            0,
            11,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            CurrentQuestion: 12,
            QuestionCount: 11));

        Assert.That(attempt.CurrentQuestion, Is.EqualTo(11));
        Assert.That(attempt.QuestionCount, Is.EqualTo(11));
    }

    [Test]
    public void SaveProgress_ShrinksQuestionCount_ClampsExistingCurrentWhenOmitted()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            openedAt,
            currentQuestion: 12,
            questionCount: 12);

        attempt.SaveProgress(new QuizAttemptProgress(
            0,
            11,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            QuestionCount: 11));

        Assert.That(attempt.CurrentQuestion, Is.EqualTo(11));
        Assert.That(attempt.QuestionCount, Is.EqualTo(11));
    }

    [Test]
    public void SaveProgress_RejectsNonPositiveQuestionProgress()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            attempt.SaveProgress(new QuizAttemptProgress(
                0,
                1,
                AnswersJson,
                GradeJson,
                SnapshotJson,
                openedAt.AddMinutes(1),
                CurrentQuestion: 0,
                QuestionCount: 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            attempt.SaveProgress(new QuizAttemptProgress(
                0,
                1,
                AnswersJson,
                GradeJson,
                SnapshotJson,
                openedAt.AddMinutes(1),
                CurrentQuestion: 1,
                QuestionCount: 0)));
    }

    [Test]
    public void Rename_UpdatesAndTrimsFullName_ForOpenedAndSubmitted()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Иванов", openedAt);

        attempt.Rename("  Иванов Иван  ");
        Assert.That(attempt.FullName, Is.EqualTo("Иванов Иван"));

        attempt.Submit(new QuizAttemptProgress(1, 1, AnswersJson, GradeJson, SnapshotJson, openedAt.AddMinutes(2)));
        attempt.Rename("  Петров Пётр  ");
        Assert.That(attempt.FullName, Is.EqualTo("Петров Пётр"));
    }

    [Test]
    public void Rename_RejectsNullEmptyOrWhitespace()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Иванов", openedAt);

        Assert.Throws<ArgumentNullException>(() => attempt.Rename(null!));
        Assert.Throws<ArgumentException>(() => attempt.Rename(""));
        Assert.Throws<ArgumentException>(() => attempt.Rename("   "));
    }

    [Test]
    public void SetClientHostName_TrimsAndTurnsWhitespaceIntoNull()
    {
        var attempt = QuizAttempt.Open(
            Guid.NewGuid(),
            "Ann",
            new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));

        attempt.SetClientHostName("  pc-05.school.local  ");
        Assert.That(attempt.ClientHostName, Is.EqualTo("pc-05.school.local"));

        attempt.SetClientHostName("   ");
        Assert.That(attempt.ClientHostName, Is.Null);

        attempt.SetClientHostName(null);
        Assert.That(attempt.ClientHostName, Is.Null);
    }

    [Test]
    public void SaveProgress_PreservesClientHostNameWhenIpUnchangedOrOmitted()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt, clientIpAddress: "10.0.0.8");
        attempt.SetClientHostName("pc-05.school.local");

        attempt.SaveProgress(Progress(openedAt.AddMinutes(1), "10.0.0.8"));
        Assert.That(attempt.ClientHostName, Is.EqualTo("pc-05.school.local"));
        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));

        attempt.SaveProgress(Progress(openedAt.AddMinutes(2), "  "));
        Assert.That(attempt.ClientHostName, Is.EqualTo("pc-05.school.local"));
        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public void SaveProgress_ClearsClientHostNameWhenIpChanges()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt, clientIpAddress: "10.0.0.8");
        attempt.SetClientHostName("pc-05.school.local");

        attempt.SaveProgress(Progress(openedAt.AddMinutes(1), "10.0.0.9"));

        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.9"));
        Assert.That(attempt.ClientHostName, Is.Null);
    }

    [Test]
    public void Submit_PreservesClientHostNameWhenIpUnchanged()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt, clientIpAddress: "10.0.0.8");
        attempt.SetClientHostName("pc-05.school.local");

        attempt.Submit(Progress(openedAt.AddMinutes(5), "10.0.0.8"));

        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));
        Assert.That(attempt.ClientHostName, Is.EqualTo("pc-05.school.local"));
    }

    [Test]
    public void Submit_ClearsClientHostNameWhenIpChangesOrBecomesNull()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var changed = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt, clientIpAddress: "10.0.0.8");
        changed.SetClientHostName("pc-05.school.local");
        changed.Submit(Progress(openedAt.AddMinutes(5), "10.0.0.9"));
        Assert.That(changed.ClientIpAddress, Is.EqualTo("10.0.0.9"));
        Assert.That(changed.ClientHostName, Is.Null);

        var cleared = QuizAttempt.Open(Guid.NewGuid(), "Bob", openedAt, clientIpAddress: "10.0.0.8");
        cleared.SetClientHostName("pc-05.school.local");
        cleared.Submit(Progress(openedAt.AddMinutes(5)));
        Assert.That(cleared.ClientIpAddress, Is.Null);
        Assert.That(cleared.ClientHostName, Is.Null);
    }

    private static QuizAttemptProgress Progress(DateTimeOffset timestamp, string? clientIpAddress = null) =>
        new(1, 1, AnswersJson, GradeJson, SnapshotJson, timestamp, ClientIpAddress: clientIpAddress);
}
