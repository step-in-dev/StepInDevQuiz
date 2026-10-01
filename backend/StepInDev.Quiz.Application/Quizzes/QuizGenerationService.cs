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
    public const int MinGeneratedChoiceCount = 3;
    public const string DefaultLanguage = "English";
    public const QuizGenerationDifficulty DefaultDifficulty = QuizGenerationDifficulty.OnLevel;
    public const QuizGenerationTypeMix DefaultTypeMix = QuizGenerationTypeMix.Mix;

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
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(settings);

        var prompt = request.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            throw new QuizGenerationException("Enter a prompt describing the quiz to create.");
        }

        var gradeLevel = request.GradeLevel?.Trim() ?? string.Empty;
        if (gradeLevel.Length == 0)
        {
            throw new QuizGenerationException("Enter the grade or year the quiz is for.");
        }

        var language = string.IsNullOrWhiteSpace(request.Language)
            ? DefaultLanguage
            : request.Language.Trim();

        var configured = settings.Normalized();
        if (!configured.IsConfigured)
        {
            throw new QuizGenerationException("Set the LLM provider URL, API key, and model in Settings.");
        }

        var questionCount = ClampQuestionCount(request.QuestionCount);
        var tools = CreateMaterialTools(request.MaterialsFolderPath);
        if (tools is not null && toolProgress is not null)
        {
            tools = new ReportingLlmToolSession(tools, toolProgress);
        }

        var hasMaterials = tools is not null;
        var content = await _chatClient.CompleteJsonAsync(
            BuildSystemPrompt(request.Difficulty, request.TypeMix, questionCount, hasMaterials),
            BuildUserPrompt(prompt, gradeLevel, language, request.Difficulty, request.TypeMix, questionCount, hasMaterials),
            configured,
            tools,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("The model returned an empty response.");
        }

        return Parse(content, questionCount);
    }

    public static int ClampQuestionCount(int questionCount)
    {
        if (questionCount <= 0)
        {
            return DefaultQuestionCount;
        }

        return Math.Clamp(questionCount, MinQuestionCount, MaxQuestionCount);
    }

    internal static ILlmToolSession? CreateMaterialTools(string? materialsFolderPath)
    {
        var path = materialsFolderPath?.Trim() ?? string.Empty;
        if (path.Length == 0)
        {
            return null;
        }

        if (!Directory.Exists(path))
        {
            throw new QuizGenerationException("The materials folder was not found or is not a folder.");
        }

        return new MaterialFolderTools(path);
    }

    internal static GeneratedQuiz Parse(string content, int questionCount)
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

        return ToGeneratedQuiz(document, ClampQuestionCount(questionCount));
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

    internal static string BuildUserPrompt(
        string prompt,
        string gradeLevel,
        string language,
        QuizGenerationDifficulty difficulty,
        QuizGenerationTypeMix typeMix,
        int questionCount,
        bool hasMaterials = false)
    {
        var materials = hasMaterials
            ? """

              Materials folder: available via list_files, grep, and read_file. Search it before writing questions.
              """
            : string.Empty;

        return $"""
            Grade: {gradeLevel}
            Language: {language}
            Difficulty: {DifficultyLabel(difficulty)}
            Question types: {TypeMixLabel(typeMix)}
            Number of questions: {questionCount}
            {materials}
            Topic and focus:
            {prompt}
            """;
    }

    internal static string BuildSystemPrompt(
        QuizGenerationDifficulty difficulty,
        QuizGenerationTypeMix typeMix,
        int questionCount,
        bool hasMaterials = false)
    {
        var intro = hasMaterials
            ? """
            You generate school quizzes for StepInDev Tests.

            You have tools to inspect a teacher-supplied materials folder (syllabus, notes, worksheets):
            - list_files: list text files in the folder
            - grep: search file contents with a regular expression
            - read_file: read a file or a range of lines

            Search those materials before writing questions. Ground items in what you find. Do not invent syllabus facts that are not in the materials or the user topic.
            When you have enough context, reply with a json object only. Do not wrap it in markdown.
            """
            : """
            You generate school quizzes for StepInDev Tests. Reply with a json object only.
            """;

        return $$"""
            {{intro}}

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
                    { "text": "Plausible mistake", "isCorrect": false },
                    { "text": "Another plausible mistake", "isCorrect": false },
                    { "text": "Third plausible mistake", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Select all that apply",
                  "type": "multiple-choice",
                  "choices": [
                    { "text": "A", "isCorrect": true },
                    { "text": "B", "isCorrect": true },
                    { "text": "C", "isCorrect": false },
                    { "text": "D", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Short answer question",
                  "type": "open-text",
                  "acceptedAnswer": "Expected answer"
                }
              ]
            }

            Audience:
            - Write the entire quiz (title, prompts, choices, accepted answers) in the language given in the user message.
            - Target the stated grade or year. Vocabulary, numbers, contexts, and cognitive demand must match that classroom — not university, not infant.
            - Difficulty is relative to that grade: {{DifficultyInstruction(difficulty)}}
            - Cover distinct parts of the topic. Do not write near-duplicate questions.
            - Choice questions: prefer four options; include at least three. Distractors are plausible same-grade mistakes, not jokes and not "all of the above" or "none of the above". Do not repeat choice text on the same question.
            - Open-text: a short, grade-appropriate accepted answer (one phrase or number), not an essay.

            Question types:
            {{TypeMixInstruction(typeMix)}}

            Rules:
            - title and every prompt must be non-empty.
            - Return exactly {{questionCount}} questions.
            - single-choice: at least three choices, exactly one with isCorrect true, no acceptedAnswer.
            - multiple-choice: at least three choices, at least one with isCorrect true, no acceptedAnswer.
            - open-text: no choices, non-empty acceptedAnswer.
            """;
    }

    internal static string DifficultyLabel(QuizGenerationDifficulty difficulty)
    {
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy => "Easy",
            QuizGenerationDifficulty.Challenge => "Challenge",
            _ => "On-level"
        };
    }

    internal static string TypeMixLabel(QuizGenerationTypeMix typeMix)
    {
        return typeMix switch
        {
            QuizGenerationTypeMix.SingleChoice => "single-choice only",
            QuizGenerationTypeMix.MultipleChoice => "multiple-choice only",
            QuizGenerationTypeMix.OpenText => "open-text only",
            QuizGenerationTypeMix.ChoiceOnly => "choice questions only",
            _ => "mix"
        };
    }

    private static string DifficultyInstruction(QuizGenerationDifficulty difficulty)
    {
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy =>
                "Easy — fluency and recall. Straightforward items a typical student at this grade should get right after the lesson.",
            QuizGenerationDifficulty.Challenge =>
                "Challenge — stretch items that are still solvable in class, not the next grade up or university.",
            _ =>
                "On-level — a typical lesson check for this classroom."
        };
    }

    private static string TypeMixInstruction(QuizGenerationTypeMix typeMix)
    {
        return typeMix switch
        {
            QuizGenerationTypeMix.SingleChoice =>
                "Use only \"single-choice\" questions. Do not include multiple-choice or open-text.",
            QuizGenerationTypeMix.MultipleChoice =>
                "Use only \"multiple-choice\" questions. Do not include single-choice or open-text.",
            QuizGenerationTypeMix.OpenText =>
                "Use only \"open-text\" questions. Do not include choice questions.",
            QuizGenerationTypeMix.ChoiceOnly =>
                "Use only \"single-choice\" and \"multiple-choice\" questions. Do not include open-text.",
            _ =>
                "Use a mix of \"single-choice\", \"multiple-choice\", and \"open-text\" questions. Do not use only one type."
        };
    }

    private static GeneratedQuiz ToGeneratedQuiz(GeneratedQuizDocument document, int questionCount)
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

        var take = Math.Min(document.Questions.Count, questionCount);
        var questions = new List<QuestionDraft>(take);
        for (var index = 0; index < take; index++)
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
        if (choices.Count < MinGeneratedChoiceCount)
        {
            throw new QuizGenerationException(
                $"Question {index + 1} must include at least {MinGeneratedChoiceCount} choices.");
        }

        var drafts = new List<ChoiceDraft>(choices.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var correctCount = 0;
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"Question {index + 1} choice {choiceIndex + 1} is missing text.");
            }

            if (!seen.Add(text))
            {
                throw new QuizGenerationException($"Question {index + 1} has duplicate choice text.");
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
        if (acceptedAnswer.Length == 0)
        {
            return;
        }

        throw new QuizGenerationException($"Question {index + 1} is a choice question and must not include an accepted answer.");
    }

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
