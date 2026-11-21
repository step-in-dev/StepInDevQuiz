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
        attempt.SaveProgress(
            1,
            2,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            progressUpdatedAt,
            focusLossCount: 3);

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

        attempt.SaveProgress(
            1,
            2,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            focusLossCount: 1,
            clientIpAddress: "10.0.0.8");

        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));
        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Opened));
    }

    [Test]
    public void SaveProgress_BlankIpLeavesExisting()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);
        attempt.SaveProgress(
            0,
            1,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            clientIpAddress: "10.0.0.8");

        attempt.SaveProgress(
            1,
            1,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(2),
            clientIpAddress: "  ");

        Assert.That(attempt.ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public void Submit_AfterSaveProgress_MarksSubmitted()
    {
        var openedAt = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);
        var submittedAt = openedAt.AddMinutes(5);
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", openedAt);
        attempt.SaveProgress(
            0,
            1,
            AnswersJson,
            GradeJson,
            SnapshotJson,
            openedAt.AddMinutes(1),
            focusLossCount: 1);

        const string submittedAnswers = """{"answers":[{"questionId":"q"}]}""";
        const string submittedGrade = """{"correct":1,"total":1,"questions":[]}""";
        attempt.Submit(
            1,
            1,
            submittedAnswers,
            submittedGrade,
            SnapshotJson,
            submittedAt,
            focusLossCount: 2,
            clientIpAddress: "192.168.1.10");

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
        attempt.Submit(1, 1, AnswersJson, GradeJson, SnapshotJson, openedAt.AddMinutes(1));

        var ex = Assert.Throws<InvalidOperationException>(() =>
            attempt.SaveProgress(0, 1, AnswersJson, GradeJson, SnapshotJson, openedAt.AddMinutes(2)));

        Assert.That(ex!.Message, Is.EqualTo("Попытка уже отправлена."));
        Assert.That(attempt.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(attempt.Correct, Is.EqualTo(1));
    }
}
