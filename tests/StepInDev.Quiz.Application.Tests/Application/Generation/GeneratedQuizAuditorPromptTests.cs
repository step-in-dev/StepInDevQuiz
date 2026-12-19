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

        Assert.That(prompt.Length, Is.LessThan(7_000));
        Assert.That(prompt, Does.Contain("Audit the questions the user message assigns"));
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
    public void BuildSystemPrompt_InstructsPreservingNestedCodeIndentationInOrderSteps()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(
            prompt,
            Does.Contain("mark ok: false if nested code lacks leading spaces"));
        Assert.That(prompt, Does.Contain("4/level Python, 2/level Pascal, before backticks"));
        Assert.That(
            prompt,
            Does.Contain("Order steps one line (keep leading spaces before backticks for nested code"));
        Assert.That(prompt, Does.Not.Contain("Order steps one line without indentation"));
    }

    [Test]
    public void OrderStyle_InstructsPreservingNestedCodeIndentationBeforeBackticks()
    {
        var style = GeneratedQuizWritingRules.OrderStyle;

        Assert.That(style, Does.Contain("spaces before the opening backtick"));
        Assert.That(style, Does.Contain("4 spaces per level in Python"));
        Assert.That(style, Does.Contain("2 spaces per level in Pascal"));
        Assert.That(style, Does.Contain("\"    `print(i)`\""));
        Assert.That(style, Does.Contain("\"  `s := s + i;`\""));
        Assert.That(style, Does.Contain("    `print(i)`"));
        Assert.That(style, Does.Not.Contain("without indentation"));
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
    [Test]
    public void BuildSystemPrompt_IncludesDomainPedagogyRules()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(prompt, Does.Contain("fill(0, 80, 255)"));
        Assert.That(prompt, Does.Contain("Была выполнена программа"));
        Assert.That(prompt, Does.Not.Contain("StepInDev"));
    }

    [Test]
    public void MatchingStyle_ForbidsDescriptiveTermsPositionalMeaningsAndWordOverlap()
    {
        var matchingStyle = GeneratedQuizWritingRules.MatchingStyle;
        var matchingOnce = GeneratedQuizWritingRules.MatchingStyleWithAtMostOnce;
        var variantPrompt = QuizVariantService.BuildSystemPrompt(hasMaterials: false, teacherInstructions: null);

        foreach (var prompt in new[] { matchingStyle, matchingOnce, variantPrompt })
        {
            Assert.That(
                prompt,
                Does.Contain("concise real term, symbol, keyword, command, or named concept"));
            Assert.That(prompt, Does.Contain("пара круглых скобок после имени"));
            Assert.That(prompt, Does.Contain("word overlap alone"));
            Assert.That(prompt, Does.Contain("`()` → «заключают список параметров функции»"));
            Assert.That(
                prompt,
                Does.Contain("use fewer pairs rather than padding with invented descriptions"));
        }
    }

    [Test]
    public void BuildUserPrompt_Challenge_ForbidsPaddingMatchingPairs()
    {
        var prompt = QuizGenerationService.BuildUserPrompt(
            "Functions",
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.All,
            5);

        Assert.That(prompt, Does.Contain("matching questions 5–6 pairs"));
        Assert.That(
            prompt,
            Does.Contain("never pad with extra terms or tautologies just to reach 5–6"));
        Assert.That(prompt, Does.Contain("never repeat or pad steps just to reach 5"));
    }

    [Test]
    public void BuildSystemPrompt_ForbidsDescriptiveTermsAndWordOverlapInMatching()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(prompt, Does.Contain("Verify every pair is accurate and terms/meanings are distinct"));
        Assert.That(prompt, Does.Contain("concise term/symbol/named concept"));
        Assert.That(prompt, Does.Contain("a meaning restates it or is only position"));
        Assert.That(prompt, Does.Contain("overlap gives the match away without knowing the topic"));
        Assert.That(
            prompt,
            Does.Contain("""{"text":"...","match":"..."},{"text":"...","match":"..."},{"text":"...","match":"..."}"""));
    }

    [Test]
    public void BuildSystemPrompt_MatchingRewriteFewShot_UsesRecallTierWhenCalibratingPoints()
    {
        var off = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);
        var on = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null, calibratePoints: true);

        Assert.That(off, Does.Not.Contain("\"tier\""));
        Assert.That(
            on,
            Does.Contain(
                """{"number":4,"ok":false,"reason":"Descriptive term.","tier":"recall","prompt":"...","choices":[{"text":"...","match":"..."}"""));
        Assert.That(
            on,
            Does.Contain(
                """{"number":3,"ok":false,"reason":"A step uses `i = n - n` only to fake a dependency.","tier":"apply","prompt":"...","choices":[{"text":"..."}"""));
        Assert.That(
            on,
            Does.Not.Contain("{\"number\":4,\"ok\":false,\"reason\":\"Descriptive term.\",\"tier\":\"apply\""));
    }

    [Test]
    public void BuildSystemPrompt_IncludesChoiceQualityAndGroundingChecks()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(prompt, Does.Contain("conspicuously longer/more detailed than distractors"));
        Assert.That(prompt, Does.Contain("two defensible answers"));
        Assert.That(prompt, Does.Contain("reveals another's answer"));
        Assert.That(prompt, Does.Contain("keep facts/terms grounded in them"));
        Assert.That(prompt, Does.Contain("Duplicates: rewrite the higher-numbered one."));
    }

    [Test]
    public void BuildSystemPrompt_IncludesStructuralWarningAndHardeningClauses()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(
            prompt,
            Does.Contain(
                "Goal and correct answer must be feasible together (e.g. moving into a required wall); no correct option adds unrequested side effects."));
        Assert.That(
            prompt,
            Does.Contain(
                "Substituting acceptedAnswer into a blank must not double punctuation; if the answer needs `()`, say so in the prompt or add the bare form to additionalAcceptedAnswers."));
        Assert.That(
            prompt,
            Does.Contain("No meta/typing-order steps (writing a line, running the program)."));
        Assert.That(
            prompt,
            Does.Contain(
                "Advisory \"warnings\" flag possible structural issues: return \"ok\": false with a fix if real, or \"ok\": true if justified."));
        Assert.That(prompt.Length, Is.LessThan(7_000));
    }

    [Test]
    public void BuildSystemPrompt_KeepsPriorOperationalAuditChecks()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(prompt, Does.Contain("nothing contradicts other questions or topic rules"));
        Assert.That(prompt, Does.Contain("check every adjacent pair (i, i + 1) and other permutations"));
        Assert.That(prompt, Does.Contain("steps must form a complete working procedure"));
        Assert.That(prompt, Does.Contain("last line, line count, or final variable"));
        Assert.That(prompt, Does.Contain("or state the expected answer directly"));
        Assert.That(prompt, Does.Contain("plus any logic/content defects"));
        Assert.That(prompt, Does.Contain("Trace every program, loop, condition, expression, formula, or table step-by-step"));
        Assert.That(prompt, Does.Contain("Verify the prompt wording agrees with openTextRule and the actual output"));
        Assert.That(prompt, Does.Contain("matching that type's schema"));
        Assert.That(prompt.Length, Is.LessThan(7_000));
    }

    [Test]
    public void GeneratorAndVariantSystemPrompts_StayCompactAndDocumentWorkField()
    {
        var generatorPrompt = QuizGenerationService.BuildSystemPrompt();
        var variantPrompt = QuizVariantService.BuildSystemPrompt(hasMaterials: false, teacherInstructions: null);

        Assert.That(generatorPrompt.Length, Is.LessThan(17_500));
        Assert.That(variantPrompt.Length, Is.LessThan(13_500));

        foreach (var prompt in new[] { generatorPrompt, variantPrompt })
        {
            Assert.That(prompt, Does.Contain("Optional \"work\" field"));
            Assert.That(prompt, Does.Contain("comparable in length and detail to the correct choice"));
        }

        foreach (var includePoints in new[] { true, false })
        {
            var example = GeneratedQuizWritingRules.JsonShapeExample(includePoints);
            var scStart = example.IndexOf("\"type\": \"single-choice\"", StringComparison.Ordinal);
            var mcStart = example.IndexOf("\"type\": \"multiple-choice\"", StringComparison.Ordinal);
            Assert.That(example[scStart..mcStart], Does.Not.Contain("\"work\":"));

            var mcWork = example.IndexOf("\"work\":", mcStart, StringComparison.Ordinal);
            var mcChoices = example.IndexOf("\"choices\":", mcStart, StringComparison.Ordinal);
            Assert.That(mcWork, Is.GreaterThan(mcStart));
            Assert.That(mcWork, Is.LessThan(mcChoices));

            var otStart = example.IndexOf("\"type\": \"open-text\"", StringComparison.Ordinal);
            var otWork = example.IndexOf("\"work\":", otStart, StringComparison.Ordinal);
            var otRule = example.IndexOf("\"openTextRule\":", otStart, StringComparison.Ordinal);
            Assert.That(otWork, Is.GreaterThan(otStart));
            Assert.That(otWork, Is.LessThan(otRule));

            var orderStart = example.IndexOf("\"type\": \"order\"", StringComparison.Ordinal);
            var orderWork = example.IndexOf("\"work\":", orderStart, StringComparison.Ordinal);
            var orderChoices = example.IndexOf("\"choices\":", orderStart, StringComparison.Ordinal);
            Assert.That(orderWork, Is.GreaterThan(orderStart));
            Assert.That(orderWork, Is.LessThan(orderChoices));

            var matchingStart = example.IndexOf("\"type\": \"matching\"", StringComparison.Ordinal);
            Assert.That(example[matchingStart..], Does.Not.Contain("\"work\":"));
        }
    }

    [Test]
    public void OrderStyle_ForbidsSwappableImportOrTopLevelCommandAlongsideDef()
    {
        var orderStyle = GeneratedQuizWritingRules.OrderStyle;
        var generatorPrompt = QuizGenerationService.BuildSystemPrompt();
        var variantPrompt = QuizVariantService.BuildSystemPrompt(hasMaterials: false, teacherInstructions: null);

        foreach (var prompt in new[] { orderStyle, generatorPrompt, variantPrompt })
        {
            Assert.That(
                prompt,
                Does.Contain(
                    "no `import` (`from robot import *`) or independent top-level command alongside `def`"));
            Assert.That(prompt, Does.Contain("a `def` body runs only when called"));
            Assert.That(prompt, Does.Contain("state imports/setup as given in the prompt instead"));
        }
    }

    [Test]
    public void BuildSystemPrompt_ForbidsSwappableImportOrTopLevelCommandWithDefInOrder()
    {
        var prompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        Assert.That(
            prompt,
            Does.Contain("no `import` or top-level command swappable with a `def`"));
        Assert.That(prompt, Does.Contain("its body runs only when called"));
        Assert.That(prompt, Does.Contain("Order rewrites may move an input/import into the prompt"));
    }

    [Test]
    public void GeneratorAndVariantSystemPrompts_PreferTwoOrMoreCorrectOnMultipleChoice()
    {
        var generatorPrompt = QuizGenerationService.BuildSystemPrompt();
        var variantPrompt = QuizVariantService.BuildSystemPrompt(hasMaterials: false, teacherInstructions: null);
        var auditorPrompt = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);

        foreach (var prompt in new[] { generatorPrompt, variantPrompt })
        {
            Assert.That(
                prompt,
                Does.Contain("at least one with isCorrect true (prefer two or more when the topic allows)"));
        }

        Assert.That(
            generatorPrompt,
            Does.Contain("for multiple-choice, include two or more working options when the topic allows"));
        Assert.That(auditorPrompt, Does.Contain("`multiple-choice` at least one true"));
    }
}
