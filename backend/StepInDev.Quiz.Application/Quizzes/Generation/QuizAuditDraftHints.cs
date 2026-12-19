using System.Text.RegularExpressions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

/// <summary>
/// Topic-agnostic structural hints attached to valid audit slots as advisory
/// <c>warnings</c>. A false positive never discards the question.
/// </summary>
internal static partial class QuizAuditDraftHints
{
    internal const string SingleCorrectMultipleChoiceWarning =
        "Only one choice is marked isCorrect; include two or more valid options when the topic allows.";

    internal const string BlankPunctuationWarning =
        "Prompt blank already has trailing punctuation that also ends acceptedAnswer; align the blank and acceptedAnswer so substitution does not duplicate punctuation.";

    internal const string CorrectChoiceLengthWarning =
        "The correct choice is noticeably longer than the distractors; balance option lengths so length does not give away the answer.";

    internal const string UniqueOrderIndentWarning =
        "Every order step has a unique indent level, which reveals the order; include at least two steps at the same indent level.";

    internal const string OrderPromptLeakWarning =
        "All ordered steps appear verbatim in the prompt; state only the goal and given inputs in the Order prompt.";

    private const double CorrectChoiceLengthRatio = 1.6;
    private const int CorrectChoiceLengthDelta = 25;
    private const int MinDistractorLength = 10;
    private const string TrailingPunctuationChars = ":;,.)]}";

    internal static IReadOnlyList<string>? Collect(QuestionContent question, QuestionContent? source = null)
    {
        ArgumentNullException.ThrowIfNull(question);

        var warnings = new List<string>(4);
        AddMultipleChoiceWarning(warnings, question, source);
        AddOpenTextBlankWarning(warnings, question);
        AddSingleChoiceLengthWarning(warnings, question);
        AddOrderWarnings(warnings, question);
        return warnings.Count == 0 ? null : warnings;
    }

    private static void AddMultipleChoiceWarning(
        List<string> warnings,
        QuestionContent question,
        QuestionContent? source)
    {
        if (question.Type != QuestionType.MultipleChoice)
        {
            return;
        }

        if (CountCorrect(question) >= 2)
        {
            return;
        }

        if (source is not null && CountCorrect(source) < 2)
        {
            return;
        }

        warnings.Add(SingleCorrectMultipleChoiceWarning);
    }

    private static void AddOpenTextBlankWarning(List<string> warnings, QuestionContent question)
    {
        if (question.Type != QuestionType.OpenText)
        {
            return;
        }

        var mode = question.OpenTextRule?.Mode;
        if (mode is not null && mode != OpenTextMode.Text)
        {
            return;
        }

        var answers = AcceptedAnswers(question);
        if (answers.Count == 0)
        {
            return;
        }

        if (HasDuplicatedBlankPunctuation(question.Prompt, answers))
        {
            warnings.Add(BlankPunctuationWarning);
        }
    }

    private static List<string> AcceptedAnswers(QuestionContent question)
    {
        var source = question.OpenTextRule?.AllAcceptedAnswers(question.AcceptedAnswer)
            ?? [question.AcceptedAnswer];
        var answers = new List<string>(source.Count);
        foreach (var answer in source)
        {
            var trimmed = answer.Trim();
            if (trimmed.Length > 0)
            {
                answers.Add(trimmed);
            }
        }

        return answers;
    }

    private static bool HasDuplicatedBlankPunctuation(string prompt, List<string> answers)
    {
        foreach (Match match in BlankPattern().Matches(prompt))
        {
            var token = TrailingPunctuationToken(prompt, match.Index + match.Length);
            if (token is not null && AllAnswersEndWith(answers, token))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AllAnswersEndWith(List<string> answers, string token) =>
        answers.Count > 0
        && answers.All(answer => answer.EndsWith(token, StringComparison.Ordinal));

    private static string? TrailingPunctuationToken(string prompt, int start)
    {
        var index = start;
        while (index < prompt.Length && char.IsWhiteSpace(prompt[index]))
        {
            index++;
        }

        if (index >= prompt.Length)
        {
            return null;
        }

        if (index + 1 < prompt.Length && prompt[index] == '(' && prompt[index + 1] == ')')
        {
            return "()";
        }

        return TrailingPunctuationChars.Contains(prompt[index])
            ? prompt[index].ToString()
            : null;
    }

    private static void AddSingleChoiceLengthWarning(List<string> warnings, QuestionContent question)
    {
        if (question.Type != QuestionType.SingleChoice || question.Choices.Count < 3)
        {
            return;
        }

        if (CountCorrect(question) != 1 || ContainsFencedCode(question))
        {
            return;
        }

        if (IsCorrectChoiceLengthOutlier(question))
        {
            warnings.Add(CorrectChoiceLengthWarning);
        }
    }

    private static bool ContainsFencedCode(QuestionContent question) =>
        question.Choices.Any(choice => choice.Text.Contains("```", StringComparison.Ordinal));

    private static bool IsCorrectChoiceLengthOutlier(QuestionContent question)
    {
        var correctLen = 0;
        var maxDistractorLen = 0;
        var distractorTotal = 0;
        var distractorCount = 0;
        foreach (var choice in question.Choices)
        {
            var length = choice.Text.Trim().Length;
            if (choice.IsCorrect)
            {
                correctLen = length;
                continue;
            }

            distractorCount++;
            distractorTotal += length;
            if (length > maxDistractorLen)
            {
                maxDistractorLen = length;
            }
        }

        if (distractorCount == 0 || maxDistractorLen < MinDistractorLength)
        {
            return false;
        }

        var meanDistractorLen = (double)distractorTotal / distractorCount;
        return correctLen >= maxDistractorLen * CorrectChoiceLengthRatio
            && correctLen - meanDistractorLen >= CorrectChoiceLengthDelta;
    }

    private static void AddOrderWarnings(List<string> warnings, QuestionContent question)
    {
        if (question.Type != QuestionType.Order || question.Choices.Count < 3)
        {
            return;
        }

        if (HasUniqueIndentPerStep(question))
        {
            warnings.Add(UniqueOrderIndentWarning);
        }

        if (HasVerbatimPromptLeak(question))
        {
            warnings.Add(OrderPromptLeakWarning);
        }
    }

    private static bool HasUniqueIndentPerStep(QuestionContent question)
    {
        var indents = new HashSet<int>();
        foreach (var choice in question.Choices)
        {
            indents.Add(OrderStepIndentation.Split(choice.Text).IndentSpaces);
        }

        return indents.Count == question.Choices.Count;
    }

    private static bool HasVerbatimPromptLeak(QuestionContent question)
    {
        foreach (var choice in question.Choices)
        {
            var body = NormalizeOrderBody(OrderStepIndentation.Split(choice.Text).Body);
            if (body.Length == 0 || !PromptContainsBounded(question.Prompt, body))
            {
                return false;
            }
        }

        return true;
    }

    private static bool PromptContainsBounded(string prompt, string body)
    {
        var start = 0;
        while (start <= prompt.Length - body.Length)
        {
            var index = prompt.IndexOf(body, start, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return false;
            }

            if (HasTokenBoundary(prompt, body, index))
            {
                return true;
            }

            start = index + 1;
        }

        return false;
    }

    private static bool HasTokenBoundary(string prompt, string body, int index)
    {
        var startBounded = !IsWordChar(body[0])
            || index == 0
            || !IsWordChar(prompt[index - 1]);
        var end = index + body.Length;
        var endBounded = !IsWordChar(body[^1])
            || end == prompt.Length
            || !IsWordChar(prompt[end]);
        return startBounded && endBounded;
    }

    private static bool IsWordChar(char value) =>
        char.IsLetterOrDigit(value) || value == '_';

    private static string NormalizeOrderBody(string body)
    {
        var trimmed = body.Trim();
        if (trimmed.Length >= 2
            && trimmed[0] == '`'
            && trimmed[^1] == '`'
            && trimmed.IndexOf('`', 1) == trimmed.Length - 1)
        {
            return trimmed[1..^1].Trim();
        }

        return trimmed;
    }

    private static int CountCorrect(QuestionContent question)
    {
        var count = 0;
        foreach (var choice in question.Choices)
        {
            if (choice.IsCorrect)
            {
                count++;
            }
        }

        return count;
    }

    [GeneratedRegex(
        @"(?:_{3,}|(?<!\w)_{1,2}(?!\w))",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex BlankPattern();
}
