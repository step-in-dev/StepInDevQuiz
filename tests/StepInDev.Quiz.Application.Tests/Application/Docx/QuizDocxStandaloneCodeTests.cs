using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.QuizDocxTestHelpers;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDocxStandaloneCodeTests
{
    [Test]
    public void BuildAndWrite_StandaloneChoice_IsPlainMonospace()
    {
        var quiz = CreateQuiz(
            "Код",
            Question.Create(
                Guid.NewGuid(),
                "Что напечатает программа?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`print(2 * 3)`", true),
                    Choice.Create(Guid.NewGuid(), "Функция `print()`", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var standalone = LineWithCode(document.Questions[0].OptionLines, "print(2 * 3)");
        var prose = LineWithCode(document.Questions[0].OptionLines, "print()");
        Assert.That(standalone.PlainInlineCode, Is.True);
        Assert.That(prose.PlainInlineCode, Is.False);

        using var word = OpenWritten(document);
        AssertPlainInlineCode(RunWithText(word, "print(2 * 3)"));
        AssertShadedInlineCode(RunWithText(word, "print()"));
    }

    [Test]
    public void BuildAndWrite_MatchingStandaloneTermAndMeaning_ArePlainMonospace()
    {
        var quiz = CreateQuiz(
            "Сопоставление",
            Question.Create(
                Guid.NewGuid(),
                "Сопоставь термины",
                QuestionType.Matching,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`def`", false, "`step2()`"),
                    Choice.Create(Guid.NewGuid(), "отступ", false, "вызывает `mod()`"),
                    Choice.Create(Guid.NewGuid(), "имя функции", false, "просто текст")
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(LineWithCode(document.Questions[0].MatchingTerms, "def").PlainInlineCode, Is.True);
        Assert.That(LineWithCode(document.Questions[0].MatchingMeanings, "step2()").PlainInlineCode, Is.True);
        Assert.That(LineWithCode(document.Questions[0].MatchingMeanings, "mod()").PlainInlineCode, Is.False);

        using var word = OpenWritten(document);
        AssertPlainInlineCode(RunWithText(word, "def"));
        AssertPlainInlineCode(RunWithText(word, "step2()"));
        AssertShadedInlineCode(RunWithText(word, "mod()"));
    }

    [Test]
    public void Write_PromptAndMultilineChoice_KeepInlineCodeBox()
    {
        var quiz = CreateQuiz(
            "Промпт",
            Question.Create(
                Guid.NewGuid(),
                "Что делает `keyword`?",
                QuestionType.MultipleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`def`\nключевое слово", true),
                    Choice.Create(Guid.NewGuid(), "обычный вариант", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(
            document.Questions[0].PromptLines.Any(line => line.PlainInlineCode),
            Is.False);
        Assert.That(
            document.Questions[0].OptionLines.Any(line => line.PlainInlineCode),
            Is.False);

        using var word = OpenWritten(document);
        AssertShadedInlineCode(RunWithText(word, "keyword"));
        AssertShadedInlineCode(RunWithText(word, "def"));
    }

    [Test]
    public void Build_MultiSpanChoice_IsNotStandalone()
    {
        var quiz = CreateQuiz(
            "Код",
            Question.Create(
                Guid.NewGuid(),
                "Что верно?",
                QuestionType.SingleChoice,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`a` и `b`", true),
                    Choice.Create(Guid.NewGuid(), "ничего", false)
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(document.Questions[0].OptionLines.Any(line => line.PlainInlineCode), Is.False);

        using var word = OpenWritten(document);
        AssertShadedInlineCode(RunWithText(word, "a"));
        AssertShadedInlineCode(RunWithText(word, "b"));
    }

    [Test]
    public void Build_MultilineMatchingCell_KeepsInlineCodeBox()
    {
        var quiz = CreateQuiz(
            "Сопоставление",
            Question.Create(
                Guid.NewGuid(),
                "Сопоставь термины",
                QuestionType.Matching,
                string.Empty,
                [
                    Choice.Create(Guid.NewGuid(), "`def`\nключевое слово", false, "начало функции"),
                    Choice.Create(Guid.NewGuid(), "отступ", false, "пробел слева"),
                    Choice.Create(Guid.NewGuid(), "имя", false, "идентификатор")
                ]));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        Assert.That(LineWithCode(document.Questions[0].MatchingTerms, "def").PlainInlineCode, Is.False);

        using var word = OpenWritten(document);
        AssertShadedInlineCode(RunWithText(word, "def"));
    }
}
