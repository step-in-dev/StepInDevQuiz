using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class OpenTextEditorViewModelTests
{
    [Test]
    public void ModeSwitch_AddsVariants_AndBuildsToleranceHint()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        question.AcceptedAnswer = "3,14";
        question.OpenText.Mode = OpenTextMode.Numeric;
        question.OpenText.NumericToleranceText = "0,01";
        question.OpenText.AddVariantCommand.Execute(null);
        question.OpenText.AdditionalAnswers[0].Text = "3.14";

        Assert.That(question.OpenText.ShowNumeric, Is.True);
        Assert.That(question.OpenText.SectionHeader, Is.EqualTo("Верные ответы"));
        Assert.That(question.OpenText.ToleranceHintText, Does.Contain("3,13"));
        Assert.That(question.OpenText.ToleranceHintText, Does.Contain("3,15"));

        var content = question.ToContent();
        Assert.That(content.OpenTextRule, Is.Not.Null);
        Assert.That(content.OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(content.OpenTextRule.NumericTolerance, Is.EqualTo(0.01m));
        Assert.That(content.OpenTextRule.AdditionalAcceptedAnswers, Does.Contain("3.14"));
    }

    [Test]
    public void UndoRedo_RestoresOpenTextVariants()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        host.Editor.FlushPendingHistoryCheckpoint();

        question.OpenText.AddVariantCommand.Execute(null);
        question.OpenText.AdditionalAnswers[0].Text = "Париж";
        host.Editor.FlushPendingHistoryCheckpoint();
        Assert.That(question.OpenText.AdditionalAnswers, Has.Count.EqualTo(1));

        host.Editor.UndoCommand.Execute(null);
        Assert.That(host.Editor.Questions[0].OpenText.AdditionalAnswers, Is.Empty);

        host.Editor.RedoCommand.Execute(null);
        Assert.That(host.Editor.Questions[0].OpenText.AdditionalAnswers, Has.Count.EqualTo(1));
        Assert.That(host.Editor.Questions[0].OpenText.AdditionalAnswers[0].Text, Is.EqualTo("Париж"));
    }

    [Test]
    public void Clipboard_CopiesOpenTextRule()
    {
        var rule = new OpenTextRule(OpenTextMode.ProgramOutput, IgnoreWhitespace: true);
        using var host = new EditorTestHost(
            QuizContentFixtures.OpenTextQuiz(openTextRule: rule, acceptedAnswer: "1\n2"));
        var source = host.Editor.Questions[0];
        host.Editor.CopyQuestionCommand.Execute(source);
        host.Editor.PasteQuestionCommand.Execute(null);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        var pasted = host.Editor.Questions[1].ToContent();
        Assert.That(pasted.OpenTextRule, Is.Not.Null);
        Assert.That(pasted.OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.ProgramOutput));
        Assert.That(pasted.OpenTextRule.IgnoreWhitespace, Is.True);
        Assert.That(pasted.Id, Is.Not.EqualTo(source.Id));
    }

    [Test]
    public void TryMergePromotedAnswer_DoesNotDirtyCleanEditor()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        Assert.That(host.Editor.IsDirty, Is.False);

        Assert.That(host.Editor.TryMergePromotedOpenTextAnswer(question.Id, "Paris"), Is.True);
        Assert.That(host.Editor.IsDirty, Is.False);
        Assert.That(question.OpenText.AdditionalAnswers.Select(item => item.Text), Does.Contain("Paris"));
    }

    [Test]
    public void TryAddAcceptedAnswer_RejectsNonNumericAndIgnoresInvalidTolerance()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        question.AcceptedAnswer = "42";
        question.OpenText.Mode = OpenTextMode.Numeric;

        Assert.That(question.OpenText.TryAddAcceptedAnswer("42 см"), Is.False);
        Assert.That(question.OpenText.TryAddAcceptedAnswer("43"), Is.True);

        question.OpenText.NumericToleranceText = "-0,1";
        Assert.That(question.OpenText.ToRule()!.NumericTolerance, Is.Null);
        Assert.That(question.OpenText.ToleranceHintText, Does.Contain("неотрицательное"));

        question.OpenText.NumericToleranceText = "abc";
        Assert.That(question.OpenText.ToRule()!.NumericTolerance, Is.Null);
        Assert.That(question.OpenText.ToleranceHintText, Does.Contain("проверяется точно"));
    }

    [Test]
    public void InvalidToleranceText_KeepsLastValidToleranceUntilCleared()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        question.AcceptedAnswer = "42";
        question.OpenText.Mode = OpenTextMode.Numeric;
        question.OpenText.NumericToleranceText = "0,1";

        question.OpenText.NumericToleranceText = "-";
        Assert.That(question.ToContent().OpenTextRule!.NumericTolerance, Is.EqualTo(0.1m));
        Assert.That(question.OpenText.ToleranceHintText, Is.EqualTo(
            "Укажите неотрицательное число — точка и запятая равнозначны. Пока сохранено ± 0,1."));

        question.OpenText.NumericToleranceText = string.Empty;
        Assert.That(question.ToContent().OpenTextRule!.NumericTolerance, Is.Null);
    }

    [Test]
    public void ModeSwitch_DropsHiddenFlagsFromSavedRule()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        question.OpenText.Mode = OpenTextMode.ProgramOutput;
        question.OpenText.IgnoreWhitespace = true;
        question.OpenText.Mode = OpenTextMode.Text;
        Assert.That(question.ToContent().OpenTextRule, Is.Null);

        question.OpenText.CaseSensitive = true;
        question.OpenText.Mode = OpenTextMode.Numeric;
        var rule = question.ToContent().OpenTextRule;
        Assert.That(rule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(rule.CaseSensitive, Is.False);
    }

    [Test]
    public void TryAddAcceptedAnswer_KeepsProgramOutputIndent()
    {
        using var host = new EditorTestHost(QuizContentFixtures.OpenTextQuiz());
        var question = host.Editor.Questions[0];
        question.OpenText.Mode = OpenTextMode.ProgramOutput;
        Assert.That(question.OpenText.TryAddAcceptedAnswer("  indented"), Is.True);
        Assert.That(question.OpenText.AdditionalAnswers[0].Text, Is.EqualTo("  indented"));
    }
}
