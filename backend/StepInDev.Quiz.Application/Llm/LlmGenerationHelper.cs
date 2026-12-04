using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Llm;

internal enum LlmRepairKind
{
    Quiz,
    Variant,
    Crossword
}

public static class LlmGenerationHelper
{
    internal static LlmSettings RequireConfigured(LlmSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var configured = settings.Normalized();
        if (!configured.IsConfigured)
        {
            throw new QuizGenerationException("Укажите адрес провайдера, ключ API и модель в настройках.");
        }

        return configured;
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
            throw new QuizGenerationException("Папка с материалами не найдена.");
        }

        return new MaterialFolderTools(path);
    }

    internal static (ILlmToolSession? Tools, string? TeacherInstructions, bool HasMaterials) CreateMaterialSession(
        string? materialsFolderPath,
        IProgress<LlmToolActivity>? toolProgress)
    {
        var tools = CreateMaterialTools(materialsFolderPath);
        string? teacherInstructions = null;
        if (tools is MaterialFolderTools materialTools)
        {
            teacherInstructions = materialTools.ReadRootAgentsFile();
        }

        if (tools is not null && toolProgress is not null)
        {
            tools = new ReportingLlmToolSession(tools, toolProgress);
        }

        return (tools, teacherInstructions, tools is not null);
    }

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

    internal static string BuildRepairUserPrompt(
        string originalUserPrompt,
        string? previousContent,
        string errorMessage,
        LlmRepairKind kind)
    {
        var previous = string.IsNullOrWhiteSpace(previousContent)
            ? "(empty)"
            : previousContent.Trim();
        var (failedLabel, keepLine, defaultError) = kind switch
        {
            LlmRepairKind.Quiz => (
                "quiz JSON",
                "Return a corrected quiz as a json object only. Do not call tools. Keep the same topic, question plan, and language. Fix only what the error requires.",
                "The previous quiz JSON was invalid."),
            LlmRepairKind.Variant => (
                "variant JSON",
                "Return a corrected quiz as a json object only. Do not call tools. Keep the same number of questions, types, and language. Fix only what the error requires. Every non-matching prompt must differ from the source; matching may keep the stem when pairs differ. Multiple-choice correct sets, order steps, and matching pairs must differ; an open-text or single-choice fixed term may stay the same. Do not make an answer wrong to make it differ.",
                "The previous quiz JSON was invalid."),
            LlmRepairKind.Crossword => (
                "crossword JSON",
                "Return a corrected crossword as a json object only. Do not call tools. Keep the same topic, words, and language. Fix only what the error requires.",
                "The previous crossword JSON was invalid."),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };
        var error = string.IsNullOrWhiteSpace(errorMessage) ? defaultError : errorMessage.Trim();

        return $"""
            The previous {failedLabel} failed validation.
            Error: {error}
            {keepLine}

            Original request:
            {originalUserPrompt.Trim()}

            Previous response:
            {previous}
            """;
    }

    internal static async Task<T> CompleteWithRepairAsync<T>(
        ILlmChatClient chatClient,
        string systemPrompt,
        string userPrompt,
        LlmSettings configured,
        ILlmToolSession? tools,
        IProgress<LlmToolActivity>? toolProgress,
        Func<string?, T> parse,
        LlmRepairKind repairKind,
        string? writingStatus = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(parse);

        var content = await chatClient.CompleteJsonAsync(
            systemPrompt,
            userPrompt,
            configured,
            tools,
            toolProgress,
            writingStatus,
            cancellationToken);

        try
        {
            return parse(content);
        }
        catch (QuizGenerationException ex)
        {
            toolProgress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.Repairing));
            var repaired = await chatClient.CompleteJsonAsync(
                systemPrompt,
                BuildRepairUserPrompt(userPrompt, content, ex.Message, repairKind),
                configured,
                tools: null,
                progress: null,
                writingStatus,
                cancellationToken);
            return parse(repaired);
        }
    }
}
