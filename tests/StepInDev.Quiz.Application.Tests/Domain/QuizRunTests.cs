using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class QuizRunTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void Create_TrimsNameAndDefaultsToActive()
    {
        var quizId = Guid.NewGuid();

        var run = QuizRun.Create(quizId, "  5 «А»  ", Now);

        Assert.That(run.QuizId, Is.EqualTo(quizId));
        Assert.That(run.Name, Is.EqualTo("5 «А»"));
        Assert.That(run.CreatedAt, Is.EqualTo(Now));
        Assert.That(run.IsActive, Is.True);
        Assert.That(run.Id, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public void Create_NullName_BecomesEmpty()
    {
        var run = QuizRun.Create(Guid.NewGuid(), null, Now);

        Assert.That(run.Name, Is.Empty);
    }

    [Test]
    public void Create_EmptyQuizId_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => QuizRun.Create(Guid.Empty, "5 «А»", Now));

        Assert.That(ex!.Message, Does.Contain("Нужен идентификатор теста."));
    }

    [Test]
    public void Create_OversizedName_IsTruncatedToMaxLength()
    {
        var oversized = new string('А', QuizRun.NameMaxLength + 5);

        var run = QuizRun.Create(Guid.NewGuid(), oversized, Now);

        Assert.That(run.Name, Has.Length.EqualTo(QuizRun.NameMaxLength));
    }

    [Test]
    public void Create_WithExplicitId_KeepsIt()
    {
        var id = Guid.NewGuid();

        var run = QuizRun.Create(Guid.NewGuid(), null, Now, isActive: false, id: id);

        Assert.That(run.Id, Is.EqualTo(id));
        Assert.That(run.IsActive, Is.False);
    }

    [Test]
    public void Rename_TrimsAndAllowsEmpty()
    {
        var run = QuizRun.Create(Guid.NewGuid(), "5 «А»", Now);

        run.Rename("  6 «Б» ");
        Assert.That(run.Name, Is.EqualTo("6 «Б»"));

        run.Rename("   ");
        Assert.That(run.Name, Is.Empty);

        run.Rename(null);
        Assert.That(run.Name, Is.Empty);
    }

    [Test]
    public void SetActive_TogglesFlag()
    {
        var run = QuizRun.Create(Guid.NewGuid(), null, Now);

        run.SetActive(false);
        Assert.That(run.IsActive, Is.False);

        run.SetActive(true);
        Assert.That(run.IsActive, Is.True);
    }

    [Test]
    public void AssignRun_SetsRunIdOnAttempt()
    {
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", Now);
        var runId = Guid.NewGuid();

        attempt.AssignRun(runId);

        Assert.That(attempt.RunId, Is.EqualTo(runId));
    }

    [Test]
    public void AssignRun_EmptyRunId_Throws()
    {
        var attempt = QuizAttempt.Open(Guid.NewGuid(), "Ann", Now);

        var ex = Assert.Throws<ArgumentException>(() => attempt.AssignRun(Guid.Empty));

        Assert.That(ex!.Message, Does.Contain("Нужен идентификатор проведения."));
        Assert.That(attempt.RunId, Is.EqualTo(Guid.Empty));
    }
}
