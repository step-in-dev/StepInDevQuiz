using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class OrderStepIndentationTests
{
    private static readonly string[] PythonIndentedSteps =
        ["`i = 1`", "`while i <= n:`", "    `print(i)`", "    `i = i + 1`"];

    private static readonly string[] PascalIndentedSteps =
        ["`s := 0;`", "`for var i := 1 to n do`", "  `begin`", "  `s := s + i;`", "`end;`"];

    private static readonly string[] DedentedSteps = ["`a`", "`b`", "    `c`", "    `d`"];

    private static readonly string[] ProseSteps = ["Раз", "Два", "Три"];

    private static readonly string[] BlankFirstSteps = [string.Empty, "`a`", "    `b`"];

    private static readonly string[] SameTokenSteps = ["`s := 0;`", "  `end;`", "`end;`"];

    private static readonly string[] RawPascalSteps = ["`s := 0;`", "  `s := s + i;`", "`WriteLn(s);`"];

    [Test]
    public void Split_LeadingSpacesOutsideBackticks()
    {
        AssertSplit("    `print(i)`", 4, "`print(i)`");
    }

    [Test]
    public void Split_LeadingSpacesInsideFullLineCodeSpan()
    {
        AssertSplit("`    print(i)`", 4, "`print(i)`");
    }

    [Test]
    public void Split_OuterAndInnerIndentAddUp()
    {
        AssertSplit("  `  x`", 4, "`x`");
    }

    [Test]
    public void Split_TabsExpandToFourSpacesOutsideAndInsideBackticks()
    {
        AssertSplit("\t`print(i)`", 4, "`print(i)`");
        AssertSplit("`\tprint(i)`", 4, "`print(i)`");
        AssertSplit("\t\t`x`", 8, "`x`");
    }

    [Test]
    public void Split_PlainIndentedText()
    {
        AssertSplit("  s := s + 1;", 2, "s := s + 1;");
    }

    [Test]
    public void Split_TrailingSpacesTrimmedWithoutLosingLeadingIndent()
    {
        AssertSplit("    `print(i)`   ", 4, "`print(i)`");
    }

    [Test]
    public void Split_MultiLineFencedStepLeftUntouched()
    {
        const string fenced = "```python\nprint(i)\n```";
        AssertSplit(fenced, 0, fenced);
    }

    [Test]
    public void Split_MixedTextAndBackticksKeepsInnerSpaces()
    {
        AssertSplit("`    x` — переменная", 0, "`    x` — переменная");
        AssertSplit("  `    x` — переменная", 2, "`    x` — переменная");
    }

    [Test]
    public void Split_WhitespaceOnlyAndBacktickOnlyWhitespaceAreEmpty()
    {
        AssertSplit("   ", 0, string.Empty);
        AssertSplit("`   `", 0, string.Empty);
        AssertSplit(null, 0, string.Empty);
    }

    [Test]
    public void NormalizeSingleStep_CanonicalizesSpacesBeforeBackticks()
    {
        Assert.That(
            OrderStepIndentation.NormalizeSingleStep("`    print(i)`"),
            Is.EqualTo("    `print(i)`"));
        Assert.That(
            OrderStepIndentation.NormalizeSingleStep("\t`s := s + i;`"),
            Is.EqualTo("    `s := s + i;`"));
        Assert.That(
            OrderStepIndentation.NormalizeSingleStep("  `s := s + i;`"),
            Is.EqualTo("  `s := s + i;`"));
        Assert.That(OrderStepIndentation.NormalizeSingleStep("   "), Is.EqualTo(string.Empty));
        Assert.That(OrderStepIndentation.NormalizeSingleStep(null), Is.EqualTo(string.Empty));
    }

    [Test]
    public void NormalizeGeneratedSteps_PreservesRelativeIndentation()
    {
        var result = OrderStepIndentation.NormalizeGeneratedSteps(
            ["`i = 1`", "`while i <= n:`", "    `print(i)`", "    `i = i + 1`"]);

        Assert.That(
            result,
            Is.EqualTo(PythonIndentedSteps));
    }

    [Test]
    public void NormalizeGeneratedSteps_CanonicalizesSpacesInsideBackticks()
    {
        var result = OrderStepIndentation.NormalizeGeneratedSteps(
            ["`i = 1`", "`while i <= n:`", "`    print(i)`", "`    i = i + 1`"]);

        Assert.That(
            result,
            Is.EqualTo(PythonIndentedSteps));
    }

    [Test]
    public void NormalizeGeneratedSteps_DedentsCommonLeadingIndent()
    {
        var result = OrderStepIndentation.NormalizeGeneratedSteps(
            ["    `a`", "    `b`", "        `c`", "        `d`"]);

        Assert.That(result, Is.EqualTo(DedentedSteps));
    }

    [Test]
    public void NormalizeGeneratedSteps_TrimsAccidentalUniformIndentOnProse()
    {
        var result = OrderStepIndentation.NormalizeGeneratedSteps(["  Раз", "  Два", "  Три"]);

        Assert.That(result, Is.EqualTo(ProseSteps));
    }

    [Test]
    public void NormalizeGeneratedSteps_BlankStepsAreEmptyAndExcludedFromMinIndent()
    {
        var result = OrderStepIndentation.NormalizeGeneratedSteps(["", "    `a`", "        `b`"]);

        Assert.That(result, Is.EqualTo(BlankFirstSteps));
    }

    [Test]
    public async Task Generate_PythonIndentedOrderSteps_SurviveParsingAndAudit()
    {
        var client = new FakeLlmChatClient(
            OrderQuestionJson(
                "Put the loop lines in order so the program prints numbers from 1 to n.",
                "`i = 1`",
                "`while i <= n:`",
                "`    print(i)`",
                "    `i = i + 1`"),
            OkAuditJson(1));

        var generated = await new QuizGenerationService(client).Generate(
            Request("Loops", 1, QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo(PythonIndentedSteps));
    }

    [Test]
    public async Task Generate_PascalIndentedOrderSteps_SurviveParsingAndAudit()
    {
        var client = new FakeLlmChatClient(
            OrderQuestionJson(
                "Put the Pascal lines in order so the program prints the sum.",
                "`s := 0;`",
                "`for var i := 1 to n do`",
                "  `begin`",
                "`  s := s + i;`",
                "`end;`"),
            OkAuditJson(1));

        var generated = await new QuizGenerationService(client).Generate(
            Request("Loops", 1, QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo(PascalIndentedSteps));
    }

    [Test]
    public async Task Generate_AuditorRewriteOfOrderQuestion_PreservesLeadingSpaces()
    {
        var client = new FakeLlmChatClient(
            OrderQuestionJson(
                "Put the loop lines in order.",
                "`i = 1`",
                "`while i <= n:`",
                "`print(i)`",
                "`i = i + 1`"),
            FixedOrderAuditJson(
                1,
                "Put the loop lines in order so the program prints numbers from 1 to n.",
                "`i = 1`",
                "`while i <= n:`",
                "    `print(i)`",
                "`    i = i + 1`"));

        var generated = await new QuizGenerationService(client).Generate(
            Request("Loops", 1, QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo(PythonIndentedSteps));
    }

    [Test]
    public void ToRequestItem_RawInvalidOrderDraft_KeepsLeadingSpaces()
    {
        var slot = new QuizAuditDraftSlot(
            Question: null,
            RawDraft: OrderDocument("`s := 0;`", "  `s := s + i;`", "`WriteLn(s);`"),
            TargetType: QuestionType.Order,
            Points: 1,
            ValidationError: "У вопроса 1 повторяется текст варианта.",
            IsLongOpenTextFailure: false,
            IsPreservedImage: false);

        var item = GeneratedQuizDraftParser.ToRequestItem(1, slot, source: null);

        Assert.That(
            item.Choices?.Select(choice => choice.Text),
            Is.EqualTo(RawPascalSteps));
    }

    [Test]
    public void EnsureAnswerDiffers_WhitespaceOnlyChangeIsRejected()
    {
        var source = OrderQuestion("`a`", "  `b`", "`c`");
        var variant = OrderQuestion("`a`", "`b`", "    `c`");

        var ex = Assert.Throws<QuizGenerationException>(
            () => QuizVariantService.EnsureAnswerDiffers(source, variant, 0));

        Assert.That(ex!.Message, Does.Contain("шаги совпадают с исходными"));
    }

    [Test]
    public void EnsureAnswerDiffers_SourceWithSpacesInsideBackticksMatchesCanonicalVariant()
    {
        var source = OrderQuestion("`s := 0;`", "`    s := s + i;`", "`WriteLn(s);`");
        var variant = OrderQuestion("`s := 0;`", "    `s := s + i;`", "`WriteLn(s);`");

        var ex = Assert.Throws<QuizGenerationException>(
            () => QuizVariantService.EnsureAnswerDiffers(source, variant, 0));

        Assert.That(ex!.Message, Does.Contain("шаги совпадают с исходными"));
    }

    [Test]
    public void EnsureAnswerDiffers_DifferentStepTokenIsAccepted()
    {
        var source = OrderQuestion("`a`", "  `b`", "`c`");
        var variant = OrderQuestion("`a`", "`x`", "`c`");

        Assert.DoesNotThrow(() => QuizVariantService.EnsureAnswerDiffers(source, variant, 0));
    }

    [Test]
    public void ToOrderSteps_WhitespaceOnlyStepThrowsNoText()
    {
        var ex = Assert.Throws<QuizGenerationException>(
            () => GeneratedQuizParser.ToOrderSteps(Choices("`a`", "   ", "`c`"), 0));

        Assert.That(ex!.Message, Is.EqualTo("У варианта 2 вопроса 1 нет текста."));
    }

    [Test]
    public void ToOrderSteps_DuplicateStepAtSameIndentThrows()
    {
        var ex = Assert.Throws<QuizGenerationException>(
            () => GeneratedQuizParser.ToOrderSteps(Choices("`a`", "  `b`", "  `b`"), 0));

        Assert.That(ex!.Message, Is.EqualTo("У вопроса 1 повторяется текст варианта."));
    }

    [Test]
    public void ToOrderSteps_SameTokenAtDifferentIndentLevelsIsAllowed()
    {
        var steps = GeneratedQuizParser.ToOrderSteps(Choices("`s := 0;`", "  `end;`", "`end;`"), 0);

        Assert.That(
            steps.Select(step => step.Text),
            Is.EqualTo(SameTokenSteps));
    }

    private static void AssertSplit(string? raw, int expectedIndent, string expectedBody)
    {
        var (indentSpaces, body) = OrderStepIndentation.Split(raw);
        Assert.That(indentSpaces, Is.EqualTo(expectedIndent), $"Indent for «{raw}»");
        Assert.That(body, Is.EqualTo(expectedBody), $"Body for «{raw}»");
    }

    private static List<GeneratedChoiceDocument> Choices(params string?[] texts) =>
        texts.Select(text => new GeneratedChoiceDocument { Text = text }).ToList();

    private static GeneratedQuestionDocument OrderDocument(params string[] steps) =>
        new()
        {
            Prompt = "Put the Pascal lines in order.",
            Type = "order",
            Choices = steps
                .Select(step => new GeneratedChoiceDocument { Text = step })
                .ToList()
        };

    private static QuestionContent OrderQuestion(params string[] steps) =>
        new(
            Guid.NewGuid(),
            "Prompt",
            QuestionType.Order,
            string.Empty,
            steps.Select(step => new ChoiceContent(Guid.NewGuid(), step, false)).ToList());
}
