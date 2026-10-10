using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class QuizFolderTests
{
    [Test]
    public void Create_TrimsName()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

        var folder = QuizFolder.Create("  Algebra  ", time);

        Assert.That(folder.Name, Is.EqualTo("Algebra"));
        Assert.That(folder.CreatedAt, Is.EqualTo(time.UtcNow));
        Assert.That(folder.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public void Create_EmptyName_Throws()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidQuizException>(() => QuizFolder.Create(" ", time));
    }

    [Test]
    public void Rename_UpdatesNameAndTimestamp()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var folder = QuizFolder.Create("Algebra", time);
        var later = time.UtcNow.AddHours(1);

        folder.Rename("Geometry", later);

        Assert.That(folder.Name, Is.EqualTo("Geometry"));
        Assert.That(folder.UpdatedAt, Is.EqualTo(later));
    }
}
