using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

/// <summary>
/// Shared JSON → <see cref="QuestionContent"/> parsing for quiz generation and variants.
/// </summary>
internal static class GeneratedQuizParser
{
    public const int MinGeneratedChoiceCount = QuizLimits.MinMatchingPairs;
    public const int MaxGeneratedOrderStepCount = 5;
    public const int MaxGeneratedMatchingPairCount = QuizLimits.MaxMatchingPairs;

    public static string StripMarkdownFence(string content) =>
        LlmGenerationHelper.StripMarkdownFence(content);

    public static GeneratedQuizDocument DeserializeDocument(string content)
    {
        var json = StripMarkdownFence(content);
        try
        {
            return JsonSerializer.Deserialize(json, GeneratedQuizJsonContext.Default.GeneratedQuizDocument)
                ?? throw new QuizGenerationException("Модель не вернула объект теста.");
        }
        catch (JsonException ex)
        {
            throw new QuizGenerationException("Модель вернула некорректный JSON.", ex);
        }
    }

    /// <summary>
    /// Converts one generated question. Returns <c>null</c> when an open-text answer is too long
    /// for its mode (more than two tokens, or program output over the line/character caps) and
    /// <paramref name="dropLongOpenText"/> is true; otherwise throws.
    /// </summary>
    public static QuestionContent? ToQuestion(
        GeneratedQuestionDocument question,
        int index,
        bool assignPoints,
        bool dropLongOpenText = true,
        OpenTextRule? enforcedOpenTextRule = null,
        int maxProgramOutputLines = GeneratedOpenTextParser.MaxGeneratedProgramOutputLines,
        int maxProgramOutputChars = GeneratedOpenTextParser.MaxGeneratedProgramOutputChars)
    {
        var prompt = question.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            throw new QuizGenerationException($"У вопроса {index + 1} нет формулировки.");
        }

        var type = ParseQuestionType(question.Type, index);
        var acceptedAnswer = question.AcceptedAnswer?.Trim() ?? string.Empty;
        var choices = question.Choices ?? [];
        var points = assignPoints
            ? ClampPoints(question.Points)
            : QuizLimits.DefaultQuestionPoints;
        if (type != QuestionType.OpenText && question.OpenTextRule is not null)
        {
            throw new QuizGenerationException($"Вопрос {index + 1} не открытый и не должен содержать openTextRule.");
        }

        switch (type)
        {
            case QuestionType.SingleChoice:
            case QuestionType.MultipleChoice:
                EnsureEmptyAcceptedAnswer(acceptedAnswer, index);
                return new QuestionContent(
                    Guid.NewGuid(),
                    prompt,
                    type,
                    string.Empty,
                    ToChoices(choices, type, index),
                    points);
            case QuestionType.OpenText:
                return GeneratedOpenTextParser.ParseQuestion(
                    question,
                    index,
                    prompt,
                    points,
                    new OpenTextParseOptions(
                        dropLongOpenText,
                        enforcedOpenTextRule,
                        maxProgramOutputLines,
                        maxProgramOutputChars));
            case QuestionType.Order:
                EnsureEmptyAcceptedAnswer(acceptedAnswer, index);
                return new QuestionContent(
                    Guid.NewGuid(),
                    prompt,
                    type,
                    string.Empty,
                    ToOrderSteps(choices, index),
                    points);
            case QuestionType.Matching:
                EnsureEmptyAcceptedAnswer(acceptedAnswer, index);
                return new QuestionContent(
                    Guid.NewGuid(),
                    prompt,
                    type,
                    string.Empty,
                    ToMatchingPairs(choices, index),
                    points);
            default:
                throw new QuizGenerationException($"У вопроса {index + 1} неподдерживаемый тип «{question.Type}».");
        }
    }

    public static string ToJsonTypeName(QuestionType type) =>
        type switch
        {
            QuestionType.SingleChoice => "single-choice",
            QuestionType.MultipleChoice => "multiple-choice",
            QuestionType.OpenText => "open-text",
            QuestionType.Order => "order",
            QuestionType.Matching => "matching",
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

    public static QuestionContent CloneWithNewIds(QuestionContent source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new QuestionContent(
            Guid.NewGuid(),
            source.Prompt ?? string.Empty,
            source.Type,
            source.AcceptedAnswer ?? string.Empty,
            source.Choices
                .Select(choice => new ChoiceContent(
                    Guid.NewGuid(),
                    choice.Text ?? string.Empty,
                    choice.IsCorrect,
                    choice.Match ?? string.Empty))
                .ToList(),
            source.Points,
            source.ImageId,
            source.OpenTextRule);
    }

    internal static int ClampPoints(int? points) =>
        points is null
            ? QuizLimits.DefaultQuestionPoints
            : QuizLimits.NormalizeQuestionPoints(points.Value);

    internal static bool TryParseQuestionType(string? type, out QuestionType parsed)
    {
        switch (type?.Trim().ToLowerInvariant())
        {
            case "single-choice" or "singlechoice":
                parsed = QuestionType.SingleChoice;
                return true;
            case "multiple-choice" or "multiplechoice":
                parsed = QuestionType.MultipleChoice;
                return true;
            case "open-text" or "opentext" or "open-question":
                parsed = QuestionType.OpenText;
                return true;
            case "order":
                parsed = QuestionType.Order;
                return true;
            case "matching":
                parsed = QuestionType.Matching;
                return true;
            default:
                parsed = default;
                return false;
        }
    }

    private static QuestionType ParseQuestionType(string? type, int index)
    {
        return TryParseQuestionType(type, out var parsed)
            ? parsed
            : throw new QuizGenerationException($"У вопроса {index + 1} неподдерживаемый тип «{type}».");
    }

    private static List<ChoiceContent> ToChoices(
        List<GeneratedChoiceDocument> choices,
        QuestionType type,
        int index)
    {
        if (choices.Count < MinGeneratedChoiceCount)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать не меньше {MinGeneratedChoiceCount} вариантов.");
        }

        if (choices.Count > QuizLimits.MaxChoicesPerQuestion)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать не больше {QuizLimits.MaxChoicesPerQuestion} вариантов.");
        }

        var result = new List<ChoiceContent>(choices.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var correctCount = 0;
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var choice = choices[choiceIndex];
            var text = choice?.Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            if (!seen.Add(text))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяется текст варианта.");
            }

            if (choice?.IsCorrect == true)
            {
                correctCount++;
            }

            result.Add(new ChoiceContent(Guid.NewGuid(), text, choice?.IsCorrect ?? false));
        }

        if (type == QuestionType.SingleChoice && correctCount != 1)
        {
            throw new QuizGenerationException($"У вопроса {index + 1} должен быть ровно один верный вариант.");
        }

        if (type == QuestionType.MultipleChoice && correctCount < 1)
        {
            throw new QuizGenerationException($"У вопроса {index + 1} должен быть хотя бы один верный вариант.");
        }

        return result;
    }

    internal static List<ChoiceContent> ToOrderSteps(
        List<GeneratedChoiceDocument> choices,
        int index)
    {
        if (choices.Count < MinGeneratedChoiceCount || choices.Count > MaxGeneratedOrderStepCount)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать от {MinGeneratedChoiceCount} до {MaxGeneratedOrderStepCount} шагов.");
        }

        var normalized = OrderStepIndentation.NormalizeGeneratedSteps(
            choices.Select(choice => choice?.Text).ToList());
        var steps = new List<ChoiceContent>(choices.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var text = normalized[choiceIndex];
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            if (!seen.Add(text))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяется текст варианта.");
            }

            steps.Add(new ChoiceContent(Guid.NewGuid(), text, false));
        }

        return steps;
    }

    private static List<ChoiceContent> ToMatchingPairs(
        List<GeneratedChoiceDocument> choices,
        int index)
    {
        if (choices.Count < MinGeneratedChoiceCount || choices.Count > MaxGeneratedMatchingPairCount)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать от {MinGeneratedChoiceCount} до {MaxGeneratedMatchingPairCount} пар.");
        }

        var pairs = new List<ChoiceContent>(choices.Count);
        var seenTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenMeanings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var choice = choices[choiceIndex];
            var text = choice?.Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            var match = choice?.Match?.Trim() ?? string.Empty;
            if (match.Length == 0)
            {
                throw new QuizGenerationException($"У пары {choiceIndex + 1} вопроса {index + 1} нет значения.");
            }

            if (!seenTerms.Add(text))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяются термины.");
            }

            if (!seenMeanings.Add(match))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяются значения.");
            }

            pairs.Add(new ChoiceContent(Guid.NewGuid(), text, false, match));
        }

        return pairs;
    }

    private static void EnsureEmptyAcceptedAnswer(string acceptedAnswer, int index)
    {
        if (acceptedAnswer.Length == 0)
        {
            return;
        }

        throw new QuizGenerationException($"Вопрос {index + 1} с вариантами не должен содержать верный ответ.");
    }
}

internal sealed class GeneratedQuizDocument
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("questions")]
    public List<GeneratedQuestionDocument>? Questions { get; set; }
}

internal sealed class GeneratedQuestionDocument
{
    [JsonPropertyName("prompt")]
    public string? Prompt { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("acceptedAnswer")]
    public string? AcceptedAnswer { get; set; }

    [JsonPropertyName("points")]
    public int? Points { get; set; }

    [JsonPropertyName("openTextRule")]
    public GeneratedOpenTextRuleDocument? OpenTextRule { get; set; }

    [JsonPropertyName("choices")]
    public List<GeneratedChoiceDocument>? Choices { get; set; }
}

internal sealed class GeneratedChoiceDocument
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("match")]
    public string? Match { get; set; }

    [JsonPropertyName("isCorrect")]
    public bool IsCorrect { get; set; }
}
