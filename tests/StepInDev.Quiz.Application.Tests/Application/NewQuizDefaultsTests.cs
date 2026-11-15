using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class NewQuizDefaultsTests
{
    [Test]
    public void Empty_UsesControlAndDefaultTimeLimit()
    {
        Assert.That(NewQuizDefaults.Empty.Mode, Is.EqualTo(QuizMode.Control));
        Assert.That(NewQuizDefaults.Empty.TimeLimitMinutes, Is.EqualTo(QuizLimits.DefaultTimeLimitMinutes));
        Assert.That(NewQuizDefaults.Empty.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
    }

    [Test]
    public void Normalized_KeepsValidTimeLimit()
    {
        var normalized = new NewQuizDefaults(QuizMode.Control, 20, QuestionShuffle.ByPoints).Normalized();

        Assert.That(normalized.Mode, Is.EqualTo(QuizMode.Control));
        Assert.That(normalized.TimeLimitMinutes, Is.EqualTo(20));
        Assert.That(normalized.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
    }

    [TestCase(0)]
    [TestCase(-5)]
    [TestCase(61)]
    [TestCase(100)]
    public void Normalized_InvalidTimeLimit_FallsBackToDefault(int minutes)
    {
        var normalized = new NewQuizDefaults(QuizMode.Control, minutes).Normalized();

        Assert.That(normalized.TimeLimitMinutes, Is.EqualTo(QuizLimits.DefaultTimeLimitMinutes));
    }

    [Test]
    public void Normalized_UndefinedQuestionShuffle_FallsBackToAll()
    {
        var normalized = new NewQuizDefaults(QuizMode.Control, 15, (QuestionShuffle)42).Normalized();

        Assert.That(normalized.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
    }

    [Test]
    public void Resolve_PracticeMode_OmitsTimeLimitAndCollection()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time, mode: QuizMode.Practice, timeLimitMinutes: 30);

        var settings = TakingSettings.Resolve(quiz);

        Assert.That(settings.Practice, Is.True);
        Assert.That(settings.CollectStudentInfo, Is.False);
        Assert.That(settings.TimeLimitMinutes, Is.Null);
        Assert.That(settings.ForwardOnly, Is.False);
    }

    [Test]
    public void Resolve_ControlMode_UsesQuizTimeLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time, mode: QuizMode.Control, timeLimitMinutes: 25);

        var settings = TakingSettings.Resolve(quiz);

        Assert.That(settings.Practice, Is.False);
        Assert.That(settings.CollectStudentInfo, Is.True);
        Assert.That(settings.TimeLimitMinutes, Is.EqualTo(25));
        Assert.That(settings.ForwardOnly, Is.True);
    }
}
