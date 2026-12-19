using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Llm;

internal enum LlmRepairKind
{
    Quiz,
    Variant,
    Crossword,
    AdditionalQuestions,
    Blueprint,
    QuizChunk,
    VariantResearch,
    VariantChunk
}

internal sealed record MaterialSession(
    ILlmToolSession? Tools,
    string? TeacherInstructions,
    bool HasMaterials,
    string? InlineFileList,
    CapturingLlmToolSession? Capture = null)
{
    public string? CapturedMaterialExcerpts =>
        Capture?.FormatCapturedExcerpts(preferredPaths: null, CapturingLlmToolSession.MaxDraftCapturedChars);

    public string? FormatDraftExcerpts(IReadOnlyCollection<string>? preferredPaths) =>
        Capture?.FormatCapturedExcerpts(preferredPaths, CapturingLlmToolSession.MaxDraftCapturedChars);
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

    internal static ILlmToolSession? CreateMaterialTools(IReadOnlyList<MaterialSelection>? materials)
    {
        var normalized = MaterialSelection.NormalizeList(materials);
        if (normalized.Count == 0)
        {
            return null;
        }

        return new MaterialFolderTools(normalized);
    }

    internal static MaterialSession CreateMaterialSession(
        IReadOnlyList<MaterialSelection>? materials,
        IProgress<LlmToolActivity>? toolProgress)
    {
        var tools = CreateMaterialTools(materials);
        string? teacherInstructions = null;
        string? inlineFileList = null;
        if (tools is MaterialFolderTools materialTools)
        {
            teacherInstructions = materialTools.ReadRootAgentsFile();
            inlineFileList = materialTools.TryBuildInlineFileList();
        }

        CapturingLlmToolSession? capture = null;
        if (tools is not null)
        {
            capture = new CapturingLlmToolSession(tools);
            tools = capture;
        }

        if (tools is not null && toolProgress is not null)
        {
            tools = new ReportingLlmToolSession(tools, toolProgress);
        }

        return new MaterialSession(tools, teacherInstructions, tools is not null, inlineFileList, capture);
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
            LlmRepairKind.AdditionalQuestions => (
                "additional questions JSON",
                "Return corrected additional questions as a json object only ({ \"questions\": [...] }). Do not call tools. Keep the same topic, question plan, and language, and do not duplicate existing questions. Fix only what the error requires.",
                "The previous questions JSON was invalid."),
            LlmRepairKind.Blueprint => (
                "blueprint JSON",
                "Return a corrected blueprint as a json object only. Do not call tools. Keep the same topic, slot count, and language. Fix only what the error requires.",
                "The previous blueprint JSON was invalid."),
            LlmRepairKind.QuizChunk => (
                "questions JSON",
                "Return corrected questions as a json object only ({ \"questions\": [...] }). Do not call tools. Keep the same assigned slots, types, and language. Fix only what the error requires.",
                "The previous questions JSON was invalid."),
            LlmRepairKind.VariantResearch => (
                "variant research JSON",
                "Return a corrected json object only ({\"title\":\"...\",\"materialFiles\":[\"file.txt\"]}). Do not call tools. Keep the same source quiz and language. Fix only what the error requires.",
                "The previous variant research JSON was invalid."),
            LlmRepairKind.VariantChunk => (
                "variant questions JSON",
                "Return corrected questions as a json object only ({ \"questions\": [...] }, plus \"title\" when the original request asked for one). Do not call tools. Keep the same assigned source questions, types, and language. Fix only what the error requires. Every non-matching prompt must differ from the source; matching may keep the stem when pairs differ. Multiple-choice correct sets, order steps, and matching pairs must differ; an open-text or single-choice fixed term may stay the same. Do not make an answer wrong to make it differ.",
                "The previous questions JSON was invalid."),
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
        LlmCompletionRequest request,
        Func<string?, T> parse,
        LlmRepairKind repairKind,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(parse);

        var initialOptions = new LlmChatCallOptions(
            request.Tools,
            request.ToolProgress,
            request.WritingStatus,
            request.ReasoningEffort,
            request.SessionLabel);
        var content = await CompleteJsonWithEmptyRetryAsync(
            chatClient,
            request.SystemPrompt,
            request.UserPrompt,
            request.Configured,
            initialOptions,
            cancellationToken);

        try
        {
            return parse(content);
        }
        catch (QuizGenerationException ex)
        {
            request.ToolProgress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.Repairing));
            var repairOptions = new LlmChatCallOptions(
                WritingStatus: request.WritingStatus,
                ReasoningEffort: request.ReasoningEffort,
                SessionLabel: request.SessionLabel);
            var repaired = await CompleteJsonWithEmptyRetryAsync(
                chatClient,
                request.SystemPrompt,
                BuildRepairUserPrompt(request.UserPrompt, content, ex.Message, repairKind),
                request.Configured,
                repairOptions,
                cancellationToken);
            return parse(repaired);
        }
    }

    private static async Task<string> CompleteJsonWithEmptyRetryAsync(
        ILlmChatClient chatClient,
        string systemPrompt,
        string userPrompt,
        LlmSettings configured,
        LlmChatCallOptions options,
        CancellationToken cancellationToken)
    {
        try
        {
            return await chatClient.CompleteJsonAsync(
                systemPrompt,
                userPrompt,
                configured,
                options,
                cancellationToken);
        }
        catch (QuizGenerationException ex) when (ex.IsEmptyResponse)
        {
            // Retry once with the same parameters when the model returns empty content.
            return await chatClient.CompleteJsonAsync(
                systemPrompt,
                userPrompt,
                configured,
                options,
                cancellationToken);
        }
    }
}
