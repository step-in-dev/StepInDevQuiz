using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class TakingPreferencesTests
{
    [Test]
    public void Empty_HasDefaultTimeLimit()
    {
        Assert.That(TakingPreferences.Empty.TimeLimitMinutes, Is.EqualTo(QuizLimits.DefaultTimeLimitMinutes));
        Assert.That(TakingPreferences.Empty.CollectStudentInfo, Is.True);
        Assert.That(TakingPreferences.Empty.ForwardOnly, Is.True);
    }

    [Test]
    public void Normalized_KeepsValidTimeLimit()
    {
        var normalized = new TakingPreferences(true, 20, ForwardOnly: false).Normalized();

        Assert.That(normalized.CollectStudentInfo, Is.True);
        Assert.That(normalized.TimeLimitMinutes, Is.EqualTo(20));
        Assert.That(normalized.ForwardOnly, Is.False);
    }

    [TestCase(0)]
    [TestCase(-5)]
    [TestCase(61)]
    [TestCase(100)]
    public void Normalized_InvalidTimeLimit_FallsBackToDefault(int minutes)
    {
        var normalized = new TakingPreferences(false, minutes).Normalized();

        Assert.That(normalized.TimeLimitMinutes, Is.EqualTo(QuizLimits.DefaultTimeLimitMinutes));
    }

    [Test]
    public void Resolve_UsesQuizOverrideIncludingNullTimeLimit()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        quiz.SetTakingSettings(true, false, null, time.UtcNow);

        var settings = TakingSettings.Resolve(quiz, new TakingPreferences(true, 30));

        Assert.That(settings.CollectStudentInfo, Is.False);
        Assert.That(settings.TimeLimitMinutes, Is.Null);
        Assert.That(settings.ForwardOnly, Is.True);
    }

    [Test]
    public void Resolve_UsesGlobalWhenOverrideOff()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        quiz.SetTakingSettings(false, true, 5, time.UtcNow);

        var settings = TakingSettings.Resolve(quiz, new TakingPreferences(false, 25, ForwardOnly: false));

        Assert.That(settings.CollectStudentInfo, Is.False);
        Assert.That(settings.TimeLimitMinutes, Is.EqualTo(25));
        Assert.That(settings.ForwardOnly, Is.False);
    }

    [Test]
    public void Resolve_UsesGlobalForwardOnlyEvenWhenQuizOverridesOtherSettings()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        quiz.SetTakingSettings(true, false, null, time.UtcNow);

        var settings = TakingSettings.Resolve(
            quiz,
            new TakingPreferences(true, 30, ForwardOnly: false));

        Assert.That(settings.CollectStudentInfo, Is.False);
        Assert.That(settings.TimeLimitMinutes, Is.Null);
        Assert.That(settings.ForwardOnly, Is.False);
    }
}
