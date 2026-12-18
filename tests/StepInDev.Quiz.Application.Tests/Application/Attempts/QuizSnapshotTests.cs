using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizSnapshotTests
{
    [Test]
    public void WithNormalizedQuestionPoints_MissingOrOutOfRange_BecomesDefault()
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Title",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    Guid.NewGuid(),
                    "Old attempt without points",
                    QuestionType.OpenText,
                    "A",
                    [],
                    0),
                new QuizSnapshotQuestion(
                    Guid.NewGuid(),
                    "Out of range",
                    QuestionType.OpenText,
                    "B",
                    [],
                    9),
                new QuizSnapshotQuestion(
                    Guid.NewGuid(),
                    "Valid",
                    QuestionType.OpenText,
                    "C",
                    [],
                    4)
            ]);

        var normalized = snapshot.WithNormalizedQuestionPoints();

        Assert.That(normalized.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(normalized.Questions[1].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(normalized.Questions[2].Points, Is.EqualTo(4));
    }

    [Test]
    public void WithNormalizedQuestionPoints_AllValid_ReturnsSameInstance()
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Title",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    Guid.NewGuid(),
                    "Valid",
                    QuestionType.OpenText,
                    "A",
                    [],
                    3)
            ]);

        var normalized = snapshot.WithNormalizedQuestionPoints();

        Assert.That(normalized, Is.SameAs(snapshot));
    }

    [Test]
    public void FromQuiz_OmitsImageId()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        var imageId = new string('a', 64);
        quiz.ReplaceContent(
            "С рисунком",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "С рисунком",
                    QuestionType.OpenText,
                    "A",
                    [],
                    new QuestionOptions(ImageId: imageId))
            ],
            time.UtcNow);

        var snapshot = QuizSnapshotBuilder.FromQuiz(quiz);
        var json = JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot);

        Assert.That(json, Does.Not.Contain("imageId"));
        Assert.That(json, Does.Not.Contain(imageId));
    }
}
