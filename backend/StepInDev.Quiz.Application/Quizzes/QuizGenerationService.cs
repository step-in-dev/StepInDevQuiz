using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizGenerationService : IQuizGenerationService
{
    public const int DefaultQuestionCount = 8;
    public const int MinQuestionCount = 1;
    public const int MaxQuestionCount = 30;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private readonly ILlmChatClient _chatClient;

    public QuizGenerationService(ILlmChatClient chatClient)
    {
        _chatClient = chatClient;
    }

    public async Task<GeneratedQuiz> Generate(
        QuizGenerationRequest request,
        LlmSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(settings);

        var prompt = request.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            throw new QuizGenerationException("Enter a prompt describing the quiz to create.");
        }

        var configured = settings.Normalized();
        if (!configured.IsConfigured)
        {
            throw new QuizGenerationException("Set the LLM provider URL, API key, and model in Settings.");
        }

        var questionCount = ClampQuestionCount(request.QuestionCount);
        var content = await _chatClient.CompleteJsonAsync(
            SystemPrompt,
            BuildUserPrompt(prompt, questionCount),
            configured,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("The model returned an empty response.");
        }

        return Parse(content);
    }

    public static int ClampQuestionCount(int questionCount)
    {
        if (questionCount <= 0)
        {
            return DefaultQuestionCount;
        }

        return Math.Clamp(questionCount, MinQuestionCount, MaxQuestionCount);
    }

    internal static GeneratedQuiz Parse(string content)
    {
        var json = StripMarkdownFence(content);
        GeneratedQuizDocument document;
        try
        {
            document = JsonSerializer.Deserialize<GeneratedQuizDocument>(json, JsonOptions)
                ?? throw new QuizGenerationException("The model did not return a quiz object.");
        }
        catch (JsonException ex)
        {
            throw new QuizGenerationException("The model did not return valid JSON.", ex);
        }

        return ToGeneratedQuiz(document);
    }

    internal static string StripMarkdownFence(string content)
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

    private static GeneratedQuiz ToGeneratedQuiz(GeneratedQuizDocument document)
    {
        var title = document.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            throw new QuizGenerationException("The generated quiz is missing a title.");
        }

        if (document.Questions is null || document.Questions.Count == 0)
        {
            throw new QuizGenerationException("The generated quiz must include at least one question.");
        }

        var questions = new List<QuestionDraft>(document.Questions.Count);
        for (var index = 0; index < document.Questions.Count; index++)
        {
            questions.Add(ToQuestionDraft(document.Questions[index], index));
        }

        return new GeneratedQuiz(title, questions);
    }

    private static QuestionDraft ToQuestionDraft(GeneratedQuestionDocument question, int index)
    {
        var prompt = question.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            throw new QuizGenerationException($"Question {index + 1} is missing a prompt.");
        }

        var type = ParseQuestionType(question.Type, index);
        var acceptedAnswer = question.AcceptedAnswer?.Trim() ?? string.Empty;
        var choices = question.Choices ?? [];

        switch (type)
        {
            case QuestionType.SingleChoice:
            case QuestionType.MultipleChoice:
                EnsureEmptyAcceptedAnswer(acceptedAnswer, index);
                return new QuestionDraft(
                    Guid.NewGuid(),
                    prompt,
                    type,
                    string.Empty,
                    ToChoiceDrafts(choices, type, index));
            case QuestionType.OpenText:
                if (choices.Count > 0)
                {
                    throw new QuizGenerationException($"Question {index + 1} is an open question and must not include choices.");
                }

                if (acceptedAnswer.Length == 0)
                {
                    throw new QuizGenerationException($"Question {index + 1} is missing an accepted answer.");
                }

                return new QuestionDraft(Guid.NewGuid(), prompt, type, acceptedAnswer, []);
            default:
                throw new QuizGenerationException($"Question {index + 1} has unsupported type '{question.Type}'.");
        }
    }

    private static QuestionType ParseQuestionType(string? type, int index)
    {
        return type?.Trim().ToLowerInvariant() switch
        {
            "single-choice" or "singlechoice" => QuestionType.SingleChoice,
            "multiple-choice" or "multiplechoice" => QuestionType.MultipleChoice,
            "open-text" or "opentext" or "open-question" => QuestionType.OpenText,
            _ => throw new QuizGenerationException($"Question {index + 1} has unsupported type '{type}'.")
        };
    }

    private static List<ChoiceDraft> ToChoiceDrafts(
        IReadOnlyList<GeneratedChoiceDocument> choices,
        QuestionType type,
        int index)
    {
        if (choices.Count < 2)
        {
            throw new QuizGenerationException($"Question {index + 1} must include at least two choices.");
        }

        var drafts = new List<ChoiceDraft>(choices.Count);
        var correctCount = 0;
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"Question {index + 1} choice {choiceIndex + 1} is missing text.");
            }

            if (choices[choiceIndex].IsCorrect)
            {
                correctCount++;
            }

            drafts.Add(new ChoiceDraft(Guid.NewGuid(), text, choices[choiceIndex].IsCorrect));
        }

        if (type == QuestionType.SingleChoice && correctCount != 1)
        {
            throw new QuizGenerationException($"Question {index + 1} must have exactly one correct choice.");
        }

        if (type == QuestionType.MultipleChoice && correctCount < 1)
        {
            throw new QuizGenerationException($"Question {index + 1} must have at least one correct choice.");
        }

        return drafts;
    }

    private static void EnsureEmptyAcceptedAnswer(string acceptedAnswer, int index)
    {
        if (acceptedAnswer.Length > 0)
        {
            throw new QuizGenerationException($"Question {index + 1} is a choice question and must not include an accepted answer.");
        }
    }

    private static string BuildUserPrompt(string prompt, int questionCount)
    {
        return $"""
            Create a quiz with {questionCount} questions based on this request:

            {prompt}
            """;
    }

    private const string SystemPrompt = """
        You generate school quizzes for StepInDev Tests. Reply with a json object only.

        Allowed question types: "single-choice", "multiple-choice", "open-text".
        Include an answer key. Do not invent other question types.

        JSON shape:
        {
          "title": "Quiz title",
          "questions": [
            {
              "prompt": "Question text",
              "type": "single-choice",
              "choices": [
                { "text": "Correct option", "isCorrect": true },
                { "text": "Wrong option", "isCorrect": false }
              ]
            },
            {
              "prompt": "Select all that apply",
              "type": "multiple-choice",
              "choices": [
                { "text": "A", "isCorrect": true },
                { "text": "B", "isCorrect": true },
                { "text": "C", "isCorrect": false }
              ]
            },
            {
              "prompt": "Short answer question",
              "type": "open-text",
              "acceptedAnswer": "Expected answer"
            }
          ]
        }

        Rules:
        - title and every prompt must be non-empty.
        - single-choice: at least two choices, exactly one with isCorrect true, no acceptedAnswer.
        - multiple-choice: at least two choices, at least one with isCorrect true, no acceptedAnswer.
        - open-text: no choices, non-empty acceptedAnswer.
        - Use a mix of the allowed types when the request does not specify one type.
        """;

    private sealed class GeneratedQuizDocument
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("questions")]
        public List<GeneratedQuestionDocument>? Questions { get; set; }
    }

    private sealed class GeneratedQuestionDocument
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("acceptedAnswer")]
        public string? AcceptedAnswer { get; set; }

        [JsonPropertyName("choices")]
        public List<GeneratedChoiceDocument>? Choices { get; set; }
    }

    private sealed class GeneratedChoiceDocument
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("isCorrect")]
        public bool IsCorrect { get; set; }
    }
}
