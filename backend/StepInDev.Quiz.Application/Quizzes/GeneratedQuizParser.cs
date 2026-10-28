using System.Text.Json;
using System.Text.Json.Serialization;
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

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public static string StripMarkdownFence(string content)
    {
        var text = content.Trim();
        if (!text.StartsWith("```", StringComparison.Ordinal))
        {
            return text;
        }

        var firstLineEnd = text.IndexOf('\n');
        if (firstLineEnd < 0)
        {
            return text;
        }

        text = text[(firstLineEnd + 1)..];
        var fence = text.LastIndexOf("```", StringComparison.Ordinal);
        if (fence >= 0)
        {
            text = text[..fence];
        }

        return text.Trim();
    }

    public static GeneratedQuizDocument DeserializeDocument(string content)
    {
        var json = StripMarkdownFence(content);
        try
        {
            return JsonSerializer.Deserialize<GeneratedQuizDocument>(json, JsonOptions)
                ?? throw new QuizGenerationException("Модель не вернула объект теста.");
        }
        catch (JsonException ex)
        {
            throw new QuizGenerationException("Модель вернула некорректный JSON.", ex);
        }
    }

    /// <summary>
    /// Converts one generated question. Returns <c>null</c> when an open-text answer has more
    /// than two tokens and <paramref name="dropLongOpenText"/> is true; otherwise throws.
    /// </summary>
    public static QuestionContent? ToQuestion(
        GeneratedQuestionDocument question,
        int index,
        bool assignPoints,
        bool dropLongOpenText = true)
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
                if (choices.Count > 0)
                {
                    throw new QuizGenerationException($"Вопрос {index + 1} — открытый и не должен содержать варианты.");
                }

                if (acceptedAnswer.Length == 0)
                {
                    throw new QuizGenerationException($"У вопроса {index + 1} нет верного ответа.");
                }

                if (!TryNormalizeOpenTextAnswer(acceptedAnswer, out var normalized))
                {
                    if (dropLongOpenText)
                    {
                        return null;
                    }

                    throw new QuizGenerationException(
                        $"У вопроса {index + 1} верный ответ должен содержать не больше двух токенов.");
                }

                return new QuestionContent(Guid.NewGuid(), prompt, type, normalized, [], points);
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
            source.ImageId);
    }

    private static int ClampPoints(int? points) =>
        points is null
            ? QuizLimits.DefaultQuestionPoints
            : QuizLimits.NormalizeQuestionPoints(points.Value);

    private static bool TryNormalizeOpenTextAnswer(string acceptedAnswer, out string normalized)
    {
        var tokens = acceptedAnswer.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length is 1 or 2)
        {
            normalized = string.Join(' ', tokens);
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    private static QuestionType ParseQuestionType(string? type, int index)
    {
        return type?.Trim().ToLowerInvariant() switch
        {
            "single-choice" or "singlechoice" => QuestionType.SingleChoice,
            "multiple-choice" or "multiplechoice" => QuestionType.MultipleChoice,
            "open-text" or "opentext" or "open-question" => QuestionType.OpenText,
            "order" => QuestionType.Order,
            "matching" => QuestionType.Matching,
            _ => throw new QuizGenerationException($"У вопроса {index + 1} неподдерживаемый тип «{type}».")
        };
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
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            if (!seen.Add(text))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяется текст варианта.");
            }

            if (choices[choiceIndex].IsCorrect)
            {
                correctCount++;
            }

            result.Add(new ChoiceContent(Guid.NewGuid(), text, choices[choiceIndex].IsCorrect));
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

    private static List<ChoiceContent> ToOrderSteps(
        List<GeneratedChoiceDocument> choices,
        int index)
    {
        if (choices.Count < MinGeneratedChoiceCount || choices.Count > MaxGeneratedOrderStepCount)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать от {MinGeneratedChoiceCount} до {MaxGeneratedOrderStepCount} шагов.");
        }

        var steps = new List<ChoiceContent>(choices.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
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
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            var match = choices[choiceIndex].Match?.Trim() ?? string.Empty;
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
