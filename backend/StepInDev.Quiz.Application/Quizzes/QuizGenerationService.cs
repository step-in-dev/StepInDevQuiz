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
    public const QuizGenerationDifficulty DefaultDifficulty = QuizGenerationDifficulty.OnLevel;
    public const QuizGenerationQuestionTypes DefaultQuestionTypes = QuizGenerationQuestionTypes.All;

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

        var questionTypes = request.QuestionTypes & QuizGenerationQuestionTypes.All;
        if (questionTypes == QuizGenerationQuestionTypes.None)
        {
            throw new QuizGenerationException("Select at least one question type.");
        }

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
            BuildSystemPrompt(request.Difficulty, questionTypes, questionCount, hasMaterials),
            BuildUserPrompt(prompt, gradeLevel, request.Difficulty, questionTypes, questionCount, hasMaterials),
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
        QuizGenerationDifficulty difficulty,
        QuizGenerationQuestionTypes questionTypes,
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
            Difficulty: {DifficultyLabel(difficulty)}
            Question types: {QuestionTypesLabel(questionTypes)}
            Number of questions: {questionCount}
            {materials}
            Topic and focus:
            {prompt}
            """;
    }

    internal static string BuildSystemPrompt(
        QuizGenerationDifficulty difficulty,
        QuizGenerationQuestionTypes questionTypes,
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

            Allowed question types: {{FormatQuotedTypeNames(TypeJsonNames(questionTypes))}}.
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
                  "acceptedAnswer": "Paris"
                }
              ]
            }

            Audience:
            - Write the entire quiz (title, prompts, choices, accepted answers) in the same language as the topic and focus text. If that text asks for a different language, use the requested language.
            - Target the stated grade or year. Vocabulary, numbers, contexts, and cognitive demand must match that classroom — not university, not infant.
            - Difficulty is relative to that grade: {{DifficultyInstruction(difficulty)}}
            - Cover distinct parts of the topic. Do not write near-duplicate questions.
            - Choice questions: prefer four options; include at least three. Distractors are plausible same-grade mistakes, not jokes and not "all of the above" or "none of the above". Do not repeat choice text on the same question.
            - Open-text: acceptedAnswer must be a single token with no spaces. If the true answer needs spaces, rewrite the question so a one-token answer works. Do not drop words from a longer answer.

            Question types:
            {{QuestionTypesInstruction(questionTypes)}}

            Rules:
            - title and every prompt must be non-empty.
            - Return exactly {{questionCount}} questions.
            - single-choice: at least three choices, exactly one with isCorrect true, no acceptedAnswer.
            - multiple-choice: at least three choices, at least one with isCorrect true, no acceptedAnswer.
            - open-text: no choices, non-empty acceptedAnswer with no spaces.
            """;
    }

    internal static string DifficultyLabel(QuizGenerationDifficulty difficulty)
    {
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy => "Easy",
            QuizGenerationDifficulty.Challenge => "Challenge",
            QuizGenerationDifficulty.Mixed => "Mixed",
            _ => "On-level"
        };
    }

    internal static string QuestionTypesLabel(QuizGenerationQuestionTypes questionTypes)
    {
        return string.Join(", ", TypeJsonNames(questionTypes));
    }

    private static string DifficultyInstruction(QuizGenerationDifficulty difficulty)
    {
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy =>
                "Easy — fluency and recall. Straightforward items a typical student at this grade should get right after the lesson.",
            QuizGenerationDifficulty.Challenge =>
                "Challenge — stretch items that are still solvable in class, not the next grade up or university.",
            QuizGenerationDifficulty.Mixed =>
                "Mixed — spread difficulty across the quiz. Include some very easy items a typical student should get right at a glance, some on-level lesson checks, and some extremely difficult items. Do not make every question the same difficulty.",
            _ =>
                "On-level — a typical lesson check for this classroom."
        };
    }

    private static string QuestionTypesInstruction(QuizGenerationQuestionTypes questionTypes)
    {
        var names = TypeJsonNames(questionTypes);
        var quoted = FormatQuotedTypeNames(names);
        if (names.Count == 1)
        {
            return $"Use only {quoted} questions. Do not include other question types.";
        }

        return $"Use only {quoted} questions. Do not include other question types. When the requested question count is greater than 1, do not use only one of them.";
    }

    private static List<string> TypeJsonNames(QuizGenerationQuestionTypes questionTypes)
    {
        var names = new List<string>(3);
        if (questionTypes.HasFlag(QuizGenerationQuestionTypes.SingleChoice))
        {
            names.Add("single-choice");
        }

        if (questionTypes.HasFlag(QuizGenerationQuestionTypes.MultipleChoice))
        {
            names.Add("multiple-choice");
        }

        if (questionTypes.HasFlag(QuizGenerationQuestionTypes.OpenText))
        {
            names.Add("open-text");
        }

        return names;
    }

    private static string FormatQuotedTypeNames(List<string> names)
    {
        return names.Count switch
        {
            0 => string.Empty,
            1 => $"\"{names[0]}\"",
            2 => $"\"{names[0]}\" and \"{names[1]}\"",
            _ => $"{string.Join(", ", names.Take(names.Count - 1).Select(name => $"\"{name}\""))}, and \"{names[^1]}\""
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
            var draft = ToQuestionDraft(document.Questions[index], index);
            if (draft is not null)
            {
                questions.Add(draft);
            }
        }

        if (questions.Count == 0)
        {
            throw new QuizGenerationException("The generated quiz must include at least one question.");
        }

        return new GeneratedQuiz(title, questions);
    }

    private static QuestionDraft? ToQuestionDraft(GeneratedQuestionDocument question, int index)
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

                if (ContainsWhiteSpace(acceptedAnswer))
                {
                    return null;
                }

                return new QuestionDraft(Guid.NewGuid(), prompt, type, acceptedAnswer, []);
            default:
                throw new QuizGenerationException($"Question {index + 1} has unsupported type '{question.Type}'.");
        }
    }

    private static bool ContainsWhiteSpace(string value)
    {
        foreach (var ch in value)
        {
            if (char.IsWhiteSpace(ch))
            {
                return true;
            }
        }

        return false;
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
