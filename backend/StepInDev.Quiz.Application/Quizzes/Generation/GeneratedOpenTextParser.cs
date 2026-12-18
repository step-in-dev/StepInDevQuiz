using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

/// <summary>
/// Mode-aware parsing of generated open-text questions and their optional <c>openTextRule</c>.
/// </summary>
internal static class GeneratedOpenTextParser
{
    public const int MaxGeneratedProgramOutputLines = 8;
    public const int MaxGeneratedProgramOutputChars = 200;

    private enum AnswerFailure
    {
        None,
        Empty,
        NotNumber,
        TooLong
    }

    public static string ToJsonModeName(OpenTextMode mode) =>
        mode switch
        {
            OpenTextMode.Numeric => "numeric",
            OpenTextMode.ProgramOutput => "program-output",
            _ => "text"
        };

    public static OpenTextMode ParseMode(string? mode, int index)
    {
        return TryParseMode(mode, out var parsed)
            ? parsed
            : throw new QuizGenerationException(
                $"У вопроса {index + 1} неподдерживаемый режим открытого ответа «{mode}».");
    }

    private static bool TryParseMode(string? mode, out OpenTextMode parsedMode)
    {
        switch (mode?.Trim().ToLowerInvariant())
        {
            case null or "" or "text":
                parsedMode = OpenTextMode.Text;
                return true;
            case "numeric" or "number":
                parsedMode = OpenTextMode.Numeric;
                return true;
            case "program-output" or "programoutput" or "program_output" or "output":
                parsedMode = OpenTextMode.ProgramOutput;
                return true;
            default:
                parsedMode = default;
                return false;
        }
    }

    /// <summary>
    /// Converts a generated open-text question. When <c>options.EnforcedRule</c> is set, the
    /// model's <c>openTextRule</c> is ignored and that rule decides how the answer is checked.
    /// Returns <c>null</c> for a too-long answer when <c>options.DropLongOpenText</c> is true.
    /// </summary>
    public static QuestionContent? ParseQuestion(
        GeneratedQuestionDocument question,
        int index,
        string prompt,
        int points,
        OpenTextParseOptions? options = null)
    {
        if (question.Choices is { Count: > 0 })
        {
            throw new QuizGenerationException($"Вопрос {index + 1} — открытый и не должен содержать варианты.");
        }

        var dropLongOpenText = options?.DropLongOpenText ?? false;
        var enforcedRule = options?.EnforcedRule;
        var maxProgramOutputLines = options?.MaxProgramOutputLines ?? MaxGeneratedProgramOutputLines;
        var maxProgramOutputChars = options?.MaxProgramOutputChars ?? MaxGeneratedProgramOutputChars;

        var rule = enforcedRule ?? ParseRule(question.OpenTextRule, index);
        var mode = rule?.Mode ?? OpenTextMode.Text;
        var failure = TryNormalizeAnswer(
            question.AcceptedAnswer,
            mode,
            maxProgramOutputLines,
            maxProgramOutputChars,
            out var primary);
        switch (failure)
        {
            case AnswerFailure.Empty:
                throw new QuizGenerationException($"У вопроса {index + 1} нет верного ответа.");
            case AnswerFailure.NotNumber:
                throw new QuizGenerationException($"У вопроса {index + 1} верный ответ должен быть числом.");
            case AnswerFailure.TooLong when dropLongOpenText:
                return null;
            case AnswerFailure.TooLong when mode == OpenTextMode.ProgramOutput:
                throw new QuizGenerationException(
                    $"У вопроса {index + 1} вывод программы слишком длинный (не больше {maxProgramOutputLines} строк и {maxProgramOutputChars} символов).");
            case AnswerFailure.TooLong:
                throw new QuizGenerationException(
                    $"У вопроса {index + 1} верный ответ должен содержать не больше двух токенов.");
        }

        if (enforcedRule is null && rule is not null)
        {
            rule = rule with
            {
                AdditionalAcceptedAnswers = ParseExtras(
                    question.OpenTextRule?.AdditionalAcceptedAnswers,
                    primary,
                    rule,
                    maxProgramOutputLines,
                    maxProgramOutputChars)
            };
        }

        return new QuestionContent(
            Guid.NewGuid(),
            prompt,
            QuestionType.OpenText,
            primary,
            [],
            points,
            OpenTextRule: rule?.NormalizeForStorage());
    }

    /// <summary>
    /// Safely parses a draft's <c>openTextRule</c> flags for audit repair: returns <c>null</c>
    /// instead of throwing on an unknown mode. A negative numeric tolerance is dropped
    /// (only the tolerance, not the mode or flags) so the intended mode stays visible.
    /// </summary>
    internal static OpenTextRule? TryParseRuleForDraft(GeneratedOpenTextRuleDocument? document)
    {
        if (document is null)
        {
            return null;
        }

        if (!TryParseMode(document.Mode, out var mode))
        {
            return null;
        }

        return new OpenTextRule(
            mode,
            CaseSensitive: document.CaseSensitive == true,
            IgnoreWhitespace: document.IgnoreWhitespace == true,
            NumericTolerance: document.NumericTolerance is > 0m ? document.NumericTolerance : null)
            .NormalizeForStorage();
    }

    internal static bool IsLongOpenTextError(string? message) =>
        message is not null
        && (message.Contains("не больше двух токенов", StringComparison.Ordinal)
            || message.Contains("вывод программы слишком длинный", StringComparison.Ordinal));

    private static OpenTextRule? ParseRule(GeneratedOpenTextRuleDocument? document, int index)
    {
        if (document is null)
        {
            return null;
        }

        var mode = ParseMode(document.Mode, index);
        if (mode == OpenTextMode.Numeric && document.NumericTolerance is < 0m)
        {
            throw new QuizGenerationException($"У вопроса {index + 1} точность не может быть отрицательной.");
        }

        return new OpenTextRule(
            mode,
            CaseSensitive: document.CaseSensitive == true,
            IgnoreWhitespace: document.IgnoreWhitespace == true,
            NumericTolerance: document.NumericTolerance is > 0m ? document.NumericTolerance : null);
    }

    private static List<string>? ParseExtras(
        List<string>? extras,
        string primary,
        OpenTextRule rule,
        int maxProgramOutputLines,
        int maxProgramOutputChars)
    {
        if (extras is null || extras.Count == 0)
        {
            return null;
        }

        var accepted = new List<string>();
        foreach (var extra in extras)
        {
            if (accepted.Count >= QuizLimits.MaxAdditionalAcceptedAnswers)
            {
                break;
            }

            var failure = TryNormalizeAnswer(
                extra,
                rule.Mode,
                maxProgramOutputLines,
                maxProgramOutputChars,
                out var normalized);
            if (failure != AnswerFailure.None
                || OpenTextMatcher.IsSingleKeyMatch(normalized, primary, rule)
                || accepted.Any(existing => OpenTextMatcher.IsSingleKeyMatch(normalized, existing, rule)))
            {
                continue;
            }

            accepted.Add(normalized);
        }

        return accepted.Count > 0 ? accepted : null;
    }

    private static AnswerFailure TryNormalizeAnswer(
        string? answer,
        OpenTextMode mode,
        int maxProgramOutputLines,
        int maxProgramOutputChars,
        out string normalized)
    {
        normalized = string.Empty;
        if (mode == OpenTextMode.ProgramOutput)
        {
            var output = (answer ?? string.Empty)
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n')
                .TrimEnd('\n');
            if (output.Trim().Length == 0)
            {
                return AnswerFailure.Empty;
            }

            if (output.Split('\n').Length > maxProgramOutputLines || output.Length > maxProgramOutputChars)
            {
                return AnswerFailure.TooLong;
            }

            normalized = output;
            return AnswerFailure.None;
        }

        var trimmed = answer?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return AnswerFailure.Empty;
        }

        if (mode == OpenTextMode.Numeric)
        {
            if (!OpenTextMatcher.TryParseNumber(trimmed, out _))
            {
                return AnswerFailure.NotNumber;
            }

            normalized = trimmed;
            return AnswerFailure.None;
        }

        var tokens = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length is not (1 or 2))
        {
            return AnswerFailure.TooLong;
        }

        normalized = string.Join(' ', tokens);
        return AnswerFailure.None;
    }
}

internal sealed class GeneratedOpenTextRuleDocument
{
    [JsonPropertyName("mode")]
    public string? Mode { get; set; }

    [JsonPropertyName("caseSensitive")]
    public bool? CaseSensitive { get; set; }

    [JsonPropertyName("ignoreWhitespace")]
    public bool? IgnoreWhitespace { get; set; }

    [JsonPropertyName("numericTolerance")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public decimal? NumericTolerance { get; set; }

    [JsonPropertyName("additionalAcceptedAnswers")]
    public List<string>? AdditionalAcceptedAnswers { get; set; }
}
