using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class QuizReadinessTests
{
    [Test]
    public void Evaluate_EmptyQuiz_ReportsNoQuestions()
    {
        var quiz = QuizAggregate.Create(new StubTimeProvider(DateTimeOffset.UtcNow));

        var issues = quiz.EvaluateReadiness();

        Assert.That(quiz.IsReady(), Is.False);
        Assert.That(issues, Has.Count.EqualTo(1));
        Assert.That(issues[0].Message, Does.Contain("нет вопросов"));
        Assert.That(issues[0].QuestionId, Is.Null);
    }

    [Test]
    public void Evaluate_EmptyPrompt_ReportsIssue()
    {
        var quiz = ReadySingleChoiceQuiz(prompt: "   ");

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("пустая формулировка"));
    }

    [Test]
    public void Evaluate_SingleChoiceWithoutCorrect_ReportsIssue()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [Choice.Create(Guid.NewGuid(), "A", false), Choice.Create(Guid.NewGuid(), "B", false)])
            ],
            time.UtcNow);

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("ровно один верный вариант"));
    }

    [Test]
    public void Evaluate_MultipleChoiceWithoutCorrect_ReportsIssue()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Pick any",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [Choice.Create(Guid.NewGuid(), "A", false), Choice.Create(Guid.NewGuid(), "B", false)])
            ],
            time.UtcNow);

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("не отмечен верный вариант"));
    }

    [Test]
    public void Evaluate_ChoiceQuestionWithOneChoice_ReportsIssue()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [Choice.Create(Guid.NewGuid(), "A", true)])
            ],
            time.UtcNow);

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("не меньше 2 вариантов"));
    }

    [Test]
    public void Evaluate_EmptyChoiceText_ReportsIssue()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "  ", false)])
            ],
            time.UtcNow);

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("пустой текст варианта"));
    }

    [Test]
    public void Evaluate_OpenTextWithoutAcceptedAnswer_ReportsIssue()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [Question.Create(Guid.NewGuid(), "Capital?", QuestionType.OpenText, "  ", [])],
            time.UtcNow);

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("не указан верный ответ"));
    }

    [Test]
    public void Evaluate_OrderWithEmptyStep_ReportsIssue()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Order",
                    QuestionType.Order,
                    string.Empty,
                    [
                        Choice.Create(Guid.NewGuid(), "First", false),
                        Choice.Create(Guid.NewGuid(), " ", false),
                        Choice.Create(Guid.NewGuid(), "Third", false)
                    ])
            ],
            time.UtcNow);

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("пустой текст шага"));
    }

    [Test]
    public void Evaluate_MatchingWithEmptyTerm_ReportsIssue()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Match",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        Choice.Create(Guid.NewGuid(), "  ", false, "one"),
                        Choice.Create(Guid.NewGuid(), "two", false, "2"),
                        Choice.Create(Guid.NewGuid(), "three", false, "3")
                    ])
            ],
            time.UtcNow);

        var issues = quiz.EvaluateReadiness();

        Assert.That(issues.Select(issue => issue.Message), Has.Some.Contain("нет термина"));
    }

    [Test]
    public void Evaluate_ReadyQuiz_ReturnsNoIssues()
    {
        var quiz = ReadySingleChoiceQuiz();

        Assert.That(quiz.IsReady(), Is.True);
        Assert.That(quiz.EvaluateReadiness(), Is.Empty);
    }

    private static QuizAggregate ReadySingleChoiceQuiz(string prompt = "Pick one")
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "Title",
            [
                Question.Create(
                    Guid.NewGuid(),
                    prompt,
                    QuestionType.SingleChoice,
                    string.Empty,
                    [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", false)])
            ],
            time.UtcNow);
        return quiz;
    }
}
