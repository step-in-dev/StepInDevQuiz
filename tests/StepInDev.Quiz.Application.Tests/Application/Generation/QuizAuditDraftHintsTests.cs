using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAuditDraftHintsTests
{
    [Test]
    public void Collect_MultipleChoiceWithOneCorrect_Warns()
    {
        var question = MultipleChoice(
            ("2/4", true),
            ("1/3", false),
            ("2/3", false));

        Assert.That(
            QuizAuditDraftHints.Collect(question),
            Is.EqualTo((string[])[QuizAuditDraftHints.SingleCorrectMultipleChoiceWarning]));
    }

    [Test]
    public void Collect_MultipleChoiceWithTwoCorrect_IsSilent()
    {
        var question = MultipleChoice(
            ("2/4", true),
            ("3/6", true),
            ("1/3", false));

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_VariantMultipleChoice_SkipsWhenSourceAlsoHasOneCorrect()
    {
        var source = MultipleChoice(
            ("2/4", true),
            ("1/3", false),
            ("2/3", false));
        var variant = MultipleChoice(
            ("4/8", true),
            ("1/5", false),
            ("3/5", false));

        Assert.That(QuizAuditDraftHints.Collect(variant, source), Is.Null);
    }

    [Test]
    public void Collect_VariantMultipleChoice_WarnsWhenSourceHadTwoCorrect()
    {
        var source = MultipleChoice(
            ("2/4", true),
            ("3/6", true),
            ("1/3", false));
        var variant = MultipleChoice(
            ("4/8", true),
            ("1/5", false),
            ("3/5", false));

        Assert.That(
            QuizAuditDraftHints.Collect(variant, source),
            Is.EqualTo((string[])[QuizAuditDraftHints.SingleCorrectMultipleChoiceWarning]));
    }

    [TestCase("while _():", "is_free()")]
    [TestCase("while ___():", "is_free()")]
    [TestCase("while is_free___():", "is_free_right()")]
    [TestCase("Complete: ___:", "foo:")]
    [TestCase("while __:", "while:")]
    public void Collect_OpenTextBlankPunctuationDuplication_Warns(string prompt, string acceptedAnswer)
    {
        var question = OpenText(prompt, acceptedAnswer);

        Assert.That(
            QuizAuditDraftHints.Collect(question),
            Is.EqualTo((string[])[QuizAuditDraftHints.BlankPunctuationWarning]));
    }

    [TestCase("while ___:", "is_free_right()")]
    [TestCase("___\n", "foo()")]
    [TestCase("Use snake_case names.", "value")]
    [TestCase("What does __init__() do?", "init")]
    [TestCase("for _ in range(5):", "i")]
    public void Collect_OpenTextBlankPunctuation_IsSilent(string prompt, string acceptedAnswer)
    {
        Assert.That(QuizAuditDraftHints.Collect(OpenText(prompt, acceptedAnswer)), Is.Null);
    }

    [Test]
    public void Collect_OpenTextNumericMode_IsSilentEvenWhenBlankPunctuationDuplicates()
    {
        var question = OpenText(
            "while ___():",
            "foo()",
            new OpenTextRule(OpenTextMode.Numeric));

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_OpenTextProgramOutputMode_IsSilentEvenWhenBlankPunctuationDuplicates()
    {
        var question = OpenText(
            "while ___():",
            "foo()",
            new OpenTextRule(OpenTextMode.ProgramOutput));

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_OpenTextBlankPunctuation_IsSilentWhenAdditionalAnswerIsBare()
    {
        var question = OpenText(
            "while ___():",
            "is_free()",
            new OpenTextRule(AdditionalAcceptedAnswers: ["is_free"]));

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_SingleChoiceLengthOutlier_Warns()
    {
        var question = SingleChoice(
            "Which statement is true?",
            "The loop continues while the condition remains true after each iteration of the body.",
            "Stops immediately",
            "Skips the first pass",
            "Runs a fixed count");

        Assert.That(
            QuizAuditDraftHints.Collect(question),
            Is.EqualTo((string[])[QuizAuditDraftHints.CorrectChoiceLengthWarning]));
    }

    [Test]
    public void Collect_SingleChoiceBalancedLengths_IsSilent()
    {
        var question = SingleChoice(
            "Which equals one half?",
            "Two quarters of the same whole",
            "One third of the same whole",
            "Two thirds of the same whole",
            "One fourth of the same whole");

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_SingleChoiceShortTokenOptions_IsSilent()
    {
        var question = SingleChoice(
            "Which token is a keyword?",
            "while",
            "print",
            "range",
            "input");

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_SingleChoiceWithFencedCode_IsSilent()
    {
        var question = SingleChoice(
            "Which snippet is valid?",
            "```\nwhile ready:\n    step()\n    extra_long_correct_choice_padding_here\n```",
            "```\nstop\n```",
            "```\nskip\n```",
            "```\nwait\n```");

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_OrderUniqueIndentPerStep_Warns()
    {
        var question = Order(
            "Put the nested steps in order.",
            "outer()",
            "    middle()",
            "        inner()");

        Assert.That(
            QuizAuditDraftHints.Collect(question),
            Is.EqualTo((string[])[QuizAuditDraftHints.UniqueOrderIndentWarning]));
    }

    [Test]
    public void Collect_OrderSharedIndentLevel_IsSilent()
    {
        var question = Order(
            "Put the nested steps in order.",
            "outer()",
            "    first()",
            "    second()");

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_OrderStepsVerbatimInPrompt_Warns()
    {
        var question = Order(
            "Order these: `open()`, `read()`, and `close()`.",
            "`open()`",
            "`read()`",
            "`close()`");

        Assert.That(
            QuizAuditDraftHints.Collect(question),
            Is.EqualTo((string[])[QuizAuditDraftHints.OrderPromptLeakWarning]));
    }

    [Test]
    public void Collect_OrderPromptMentionsOnlySetup_IsSilent()
    {
        var question = Order(
            "The file is already selected. Put the remaining steps in order.",
            "Open the file",
            "Read the contents",
            "Close the file");

        Assert.That(QuizAuditDraftHints.Collect(question), Is.Null);
    }

    [Test]
    public void Collect_OrderGoalWordingThatOnlyContainsStepSubstrings_IsSilent()
    {
        var english = Order(
            "After opening the file and reading it, printing is done. Order the steps.",
            "open",
            "read",
            "print");
        var russian = Order(
            "После чтения файла программа печатает результат. Расставьте шаги.",
            "Прочитать файл",
            "Напечатать результат",
            "Закрыть файл");

        Assert.That(QuizAuditDraftHints.Collect(english), Is.Null);
        Assert.That(QuizAuditDraftHints.Collect(russian), Is.Null);
    }

    [Test]
    public void Collect_OrderPromptListsShortSteps_Warns()
    {
        var question = Order(
            "Use n=0, then i=1, then s=2. Order the steps.",
            "n=0",
            "i=1",
            "s=2");

        Assert.That(
            QuizAuditDraftHints.Collect(question),
            Is.EqualTo((string[])[QuizAuditDraftHints.OrderPromptLeakWarning]));
    }

    [Test]
    public void BuildUserPrompt_OmitsWarningsForCleanQuestion()
    {
        var item = ToRequestItem(OpenText("Write one half as a decimal.", "0.5"));
        var prompt = GeneratedQuizAuditor.BuildUserPrompt([item]);

        Assert.That(item.Warnings, Is.Null);
        Assert.That(prompt, Does.Not.Contain("\"warnings\""));
    }

    [Test]
    public void BuildUserPrompt_SerializesCamelCaseWarningsWhenTriggered()
    {
        var item = ToRequestItem(MultipleChoice(
            ("2/4", true),
            ("1/3", false),
            ("2/3", false)));
        var prompt = GeneratedQuizAuditor.BuildUserPrompt([item]);

        Assert.That(item.Warnings, Is.EqualTo((string[])[QuizAuditDraftHints.SingleCorrectMultipleChoiceWarning]));
        Assert.That(prompt, Does.Contain("\"warnings\":["));
        Assert.That(prompt, Does.Contain(QuizAuditDraftHints.SingleCorrectMultipleChoiceWarning));
        Assert.That(prompt, Does.Not.Contain("\"Warnings\""));
    }

    [Test]
    public void ToRequestItem_PassesVariantSourceIntoHintCollection()
    {
        var source = MultipleChoice(
            ("2/4", true),
            ("1/3", false),
            ("2/3", false));
        var variant = MultipleChoice(
            ("4/8", true),
            ("1/5", false),
            ("3/5", false));

        var item = ToRequestItem(variant, source);

        Assert.That(item.Warnings, Is.Null);
        Assert.That(item.Source, Is.Not.Null);
    }

    [Test]
    public void ToRequestItem_InvalidSlot_OmitsWarnings()
    {
        var slot = new QuizAuditDraftSlot(
            Question: null,
            RawDraft: new GeneratedQuestionDocument
            {
                Prompt = "Select equivalent fractions.",
                Type = "multiple-choice",
                Choices =
                [
                    new GeneratedChoiceDocument { Text = "2/4", IsCorrect = true },
                    new GeneratedChoiceDocument { Text = "1/3", IsCorrect = false },
                    new GeneratedChoiceDocument { Text = "2/3", IsCorrect = false }
                ]
            },
            TargetType: QuestionType.MultipleChoice,
            Points: 1,
            ValidationError: "У вопроса 1 нет формулировки.",
            IsLongOpenTextFailure: false,
            IsPreservedImage: false);

        var item = GeneratedQuizDraftParser.ToRequestItem(1, slot, source: null);

        Assert.That(item.Warnings, Is.Null);
        Assert.That(item.ValidationError, Is.EqualTo("У вопроса 1 нет формулировки."));
    }

    private static QuizAuditRequestItem ToRequestItem(
        QuestionContent question,
        QuestionContent? source = null)
    {
        var slot = new QuizAuditDraftSlot(
            Question: question,
            RawDraft: null,
            TargetType: question.Type,
            Points: question.Points,
            ValidationError: null,
            IsLongOpenTextFailure: false,
            IsPreservedImage: false);
        return GeneratedQuizDraftParser.ToRequestItem(1, slot, source);
    }

    private static QuestionContent MultipleChoice(params (string Text, bool Correct)[] choices) =>
        new(
            Guid.NewGuid(),
            "Select equivalent fractions.",
            QuestionType.MultipleChoice,
            string.Empty,
            ToChoices(choices));

    private static QuestionContent SingleChoice(string prompt, string correct, params string[] distractors)
    {
        var choices = new List<ChoiceContent>(1 + distractors.Length)
        {
            new(Guid.NewGuid(), correct, true)
        };
        foreach (var distractor in distractors)
        {
            choices.Add(new ChoiceContent(Guid.NewGuid(), distractor, false));
        }

        return new QuestionContent(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            choices);
    }

    private static QuestionContent OpenText(
        string prompt,
        string acceptedAnswer,
        OpenTextRule? rule = null) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.OpenText,
            acceptedAnswer,
            [],
            OpenTextRule: rule);

    private static QuestionContent Order(string prompt, params string[] steps) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.Order,
            string.Empty,
            steps.Select(step => new ChoiceContent(Guid.NewGuid(), step, false)).ToList());

    private static List<ChoiceContent> ToChoices(params (string Text, bool Correct)[] choices) =>
        choices.Select(choice => new ChoiceContent(Guid.NewGuid(), choice.Text, choice.Correct)).ToList();
}
