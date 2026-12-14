using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedQuizAuditorPromptTests
{
    [Test]
    public void BuildSystemPrompt_ForbidsCompleteSolvedProgramInOrderPrompt()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(
            prompt,
            Does.Contain("mark ok: false if the prompt contains the complete solved program or the ordered steps"));
        Assert.That(prompt, Does.Contain("never put the complete program or ordered steps in the Order prompt"));
        Assert.That(prompt, Does.Contain("state only the goal and any given inputs"));
    }

    [Test]
    public void BuildSystemPrompt_StaysCompact()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(prompt.Length, Is.LessThan(5_500));
        Assert.That(
            prompt,
            Does.Contain("Output compact minified JSON on a single line without indentation"));
    }

    [Test]
    public void BuildSystemPrompt_IsStaticAndIncludesTeacherInstructionsWhenProvided()
    {
        var first = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);
        var second = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);
        var withTeacher = GeneratedQuizAuditor.BuildSystemPrompt("Use short prompts.");

        Assert.That(second, Is.EqualTo(first));
        Assert.That(first, Does.Not.EndWith("\n\n"));
        Assert.That(withTeacher, Does.StartWith(first));
        Assert.That(withTeacher, Does.Contain("----- AGENTS.md -----"));
        Assert.That(withTeacher, Does.Contain("Use short prompts."));
        Assert.That(withTeacher, Does.Contain("----- end AGENTS.md -----"));
    }

    [Test]
    public void BuildSystemPrompt_IncludesReplacementBounds()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(prompt, Does.Contain("Replacement bounds: `order` 3–5 steps"));
        Assert.That(prompt, Does.Contain("`matching` 3–6 pairs of `{ \"text\", \"match\" }`"));
        Assert.That(prompt, Does.Contain("choice questions at least 3 choices"));
        Assert.That(prompt, Does.Contain("`single-choice` exactly one true"));
        Assert.That(prompt, Does.Contain("`multiple-choice` at least one true"));
    }

    [Test]
    public void OrderStyle_ForbidsCompleteProgramInOrderPrompt()
    {
        Assert.That(
            GeneratedQuizWritingRules.OrderStyle,
            Does.Contain("Never put the complete program, solution, or ordered steps inside the prompt"));
        Assert.That(
            GeneratedQuizWritingRules.OrderStyle,
            Does.Contain("state only the goal and any pre-existing inputs"));
    }
}
