using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class OpenTextReadinessTests
{
    [Test]
    public void Save_AllowsIncompleteOpenTextDraft()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        var extras = Enumerable.Repeat(" ", 2).ToArray();
        var question = Question.Create(
            Guid.NewGuid(),
            "  ",
            QuestionType.OpenText,
            string.Empty,
            [],
            new QuestionOptions(OpenTextRule: new OpenTextRule(
                OpenTextMode.Numeric,
                NumericTolerance: 0.5m,
                AdditionalAcceptedAnswers: extras)));

        Assert.DoesNotThrow(() => quiz.ReplaceContent("Draft", [question], time.UtcNow));
        Assert.That(quiz.IsReady(), Is.False);
    }

    [Test]
    public void Save_RejectsOpenTextRuleOnChoiceQuestion()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Pick",
            QuestionType.SingleChoice,
            string.Empty,
            [Choice.Create(Guid.NewGuid(), "A", true), Choice.Create(Guid.NewGuid(), "B", false)],
            new QuestionOptions(OpenTextRule: new OpenTextRule(CaseSensitive: true)));

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));
        Assert.That(ex!.Message, Is.EqualTo("У вопроса 1 заданы настройки открытого ответа."));
    }

    [Test]
    public void Save_RejectsNegativeTolerance()
    {
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Number",
            QuestionType.OpenText,
            "1",
            [],
            new QuestionOptions(OpenTextRule: new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: -0.1m)));

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));
        Assert.That(ex!.Message, Is.EqualTo("У вопроса 1 точность не может быть отрицательной."));
    }

    [Test]
    public void Save_RejectsTooManyAdditionalAnswers()
    {
        var extras = Enumerable.Range(0, QuizLimits.MaxAdditionalAcceptedAnswers + 1)
            .Select(i => $"a{i}")
            .ToArray();
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var quiz = QuizAggregate.Create(time);
        var question = Question.Create(
            Guid.NewGuid(),
            "Synonyms",
            QuestionType.OpenText,
            "a",
            [],
            new QuestionOptions(OpenTextRule: new OpenTextRule(AdditionalAcceptedAnswers: extras)));

        var ex = Assert.Throws<InvalidQuizException>(() => quiz.ReplaceContent("Title", [question], time.UtcNow));
        Assert.That(ex!.Message, Is.EqualTo("У вопроса 1 слишком много дополнительных ответов."));
    }

    [Test]
    public void Readiness_ReportsEmptyPrimaryAndAdditionalAndNonNumericKeys()
    {
        var extras = new[] { "  ", "not-a-number" };
        var question = Question.Create(
            Guid.NewGuid(),
            "Value",
            QuestionType.OpenText,
            "  ",
            [],
            new QuestionOptions(OpenTextRule: new OpenTextRule(OpenTextMode.Numeric, AdditionalAcceptedAnswers: extras)));

        var issues = QuizReadiness.Evaluate([question]).Select(issue => issue.Message).ToList();
        Assert.That(issues, Does.Contain("У вопроса 1 не указан верный ответ."));
        Assert.That(issues, Does.Contain("У вопроса 1 есть пустой дополнительный ответ."));
        Assert.That(issues, Does.Contain("У вопроса 1 дополнительный ответ должен быть числом."));
    }

    [Test]
    public void Readiness_ReportsNonNumericPrimary()
    {
        var question = Question.Create(
            Guid.NewGuid(),
            "Value",
            QuestionType.OpenText,
            "pi",
            [],
            new QuestionOptions(OpenTextRule: new OpenTextRule(OpenTextMode.Numeric)));

        var issues = QuizReadiness.Evaluate([question]);
        Assert.That(issues.Select(issue => issue.Message), Does.Contain("У вопроса 1 верный ответ должен быть числом."));
    }

    [Test]
    public void TryAddAcceptedAnswer_RejectsNonNumericAndKeepsProgramIndent()
    {
        var numeric = Question.Create(
            Guid.NewGuid(),
            "Value",
            QuestionType.OpenText,
            "42",
            [],
            new QuestionOptions(OpenTextRule: new OpenTextRule(OpenTextMode.Numeric)));
        Assert.That(numeric.TryAddAcceptedAnswer("42 см"), Is.False);
        Assert.That(numeric.TryAddAcceptedAnswer("43"), Is.True);
        Assert.That(numeric.OpenTextRule!.AdditionalAcceptedAnswers, Does.Contain("43"));

        var program = Question.Create(
            Guid.NewGuid(),
            "Output",
            QuestionType.OpenText,
            "hello",
            [],
            new QuestionOptions(OpenTextRule: new OpenTextRule(OpenTextMode.ProgramOutput)));
        Assert.That(program.TryAddAcceptedAnswer("  indented"), Is.True);
        Assert.That(program.OpenTextRule!.AdditionalAcceptedAnswers, Does.Contain("  indented"));
    }
}
