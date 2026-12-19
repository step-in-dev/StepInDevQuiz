using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizVariantParallelDraft
{
    public static async Task<(QuizAuditDraft Draft, string? MaterialExcerpts)> DraftAsync(
        ILlmChatClient chatClient,
        LlmSettings configured,
        MaterialSession materialSession,
        QuizContent source,
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots,
        IProgress<LlmToolActivity>? toolProgress,
        CancellationToken cancellationToken)
    {
        var imageSlots = new List<(int Index, QuestionContent Question)>();
        for (var index = 0; index < source.Questions.Count; index++)
        {
            var question = source.Questions[index];
            if (!string.IsNullOrWhiteSpace(question.ImageId))
            {
                imageSlots.Add((index, question));
            }
        }

        var research = materialSession.HasMaterials
            ? await ResearchAsync(chatClient, configured, materialSession, source, textSlots, toolProgress, cancellationToken)
            : null;
        var excerpts = materialSession.HasMaterials
            ? materialSession.FormatDraftExcerpts(research?.MaterialFiles)
            : null;
        var titleFromResearch = research?.Title?.Trim() ?? string.Empty;
        var prefix = BuildSharedPrefix(source, textSlots, excerpts);
        var systemPrompt = BuildChunkSystemPrompt(materialSession, excerpts);
        toolProgress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.WritingQuestions));

        var ranges = QuizShardPartitioner.Partition(
            textSlots.Count,
            QuizShardPartitioner.DraftChunkSize(textSlots.Count));
        var chunkCall = new VariantChunkCall(chatClient, configured, source, textSlots, prefix, systemPrompt);
        var chunks = await QuizShardPartitioner.RunBoundedAsync(
            ranges,
            (range, index, token) => DraftChunkAsync(
                chunkCall,
                range,
                expectTitle: titleFromResearch.Length == 0 && index == 0,
                token),
            QuizShardPartitioner.MaxConcurrency,
            cancellationToken);

        var title = titleFromResearch.Length > 0
            ? titleFromResearch
            : chunks.Select(chunk => chunk.Title).FirstOrDefault(value => value.Length > 0)
                ?? QuizVariantTitle.BaseTitle(source.Title);
        var draft = MergeSlots(source, imageSlots, chunks);
        return (new QuizAuditDraft(title, draft), excerpts);
    }

    private static async Task<VariantResearchDocument> ResearchAsync(
        ILlmChatClient chatClient,
        LlmSettings configured,
        MaterialSession materialSession,
        QuizContent source,
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots,
        IProgress<LlmToolActivity>? toolProgress,
        CancellationToken cancellationToken)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules(
            "stop searching and work from the source questions alone");
        var systemPrompt = $$"""
            You research materials for a parallel quiz variant.

            {{MaterialPromptGuidance.ToolCatalogBlock}}

            {{searchRules}}
            Reply with a json object only: {"title":"...","materialFiles":["file.txt"]}.
            - Write the title in the same language as the source quiz.
            - materialFiles lists the materials files you actually used; omit it or use [] when none were read.{{GeneratedQuizWritingRules.TeacherInstructionsBlock(materialSession.TeacherInstructions)}}
            """;
        var userPrompt = BuildResearchUserPrompt(source, textSlots, materialSession.InlineFileList);
        var completionRequest = new LlmCompletionRequest(
            systemPrompt,
            userPrompt,
            configured,
            materialSession.Tools,
            toolProgress,
            LlmGenerationStatuses.PlanningQuiz,
            LlmReasoningEffort.None)
        {
            SessionLabel = "Variant research"
        };
        return await LlmGenerationHelper.CompleteWithRepairAsync(
            chatClient,
            completionRequest,
            ParseResearch,
            LlmRepairKind.VariantResearch,
            cancellationToken);
    }

    private static string BuildResearchUserPrompt(
        QuizContent source,
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots,
        string? materialFilesSummary)
    {
        var builder = new StringBuilder();
        builder.Append("Source title: ").Append(source.Title.Trim()).AppendLine();
        builder.Append("Number of source questions: ")
            .Append(textSlots.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .AppendLine();
        builder.Append(MaterialPromptGuidance.FormatUserMaterialsBlock(
            "Keep terms and notation from those files.",
            materialFilesSummary));
        builder.AppendLine();
        builder.AppendLine("Source questions (JSON array; read-only context for terms, notation, and facts):");
        builder.AppendLine(QuizVariantService.SerializeSourceQuestions(textSlots));
        builder.AppendLine();
        builder.Append("Return only the variant title and the materials files you used. Do not rewrite the questions yet.");
        return builder.ToString();
    }

    private static VariantResearchDocument ParseResearch(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        try
        {
            return JsonSerializer.Deserialize(
                    LlmGenerationHelper.StripMarkdownFence(content),
                    QuizBlueprintJsonContext.Default.VariantResearchDocument)
                ?? new VariantResearchDocument();
        }
        catch (JsonException ex)
        {
            throw new QuizGenerationException("Модель вернула некорректный JSON.", ex);
        }
    }

    private static async Task<(string Title, IReadOnlyList<(int Index, QuizAuditDraftSlot Slot)> Slots)> DraftChunkAsync(
        VariantChunkCall call,
        (int StartIndex, int Count) range,
        bool expectTitle,
        CancellationToken cancellationToken)
    {
        var chunk = call.TextSlots.Skip(range.StartIndex).Take(range.Count).ToList();
        var first = range.StartIndex + 1;
        var last = range.StartIndex + range.Count;
        var titleRule = expectTitle
            ? " Include a non-empty \"title\" field."
            : " Do not include a title field.";
        var userPrompt = call.Prefix
            + "\n\nAssignment: rewrite ONLY source question numbers "
            + first
            + " to "
            + last
            + " ("
            + range.Count
            + " questions) in order."
            + titleRule
            + (expectTitle
                ? " Return { \"title\": \"...\", \"questions\": [...] } with exactly "
                : " Return { \"questions\": [...] } with exactly ")
            + range.Count
            + " questions.";
        var completionRequest = new LlmCompletionRequest(
            call.SystemPrompt,
            userPrompt,
            call.Configured,
            Tools: null,
            ToolProgress: null,
            WritingStatus: LlmGenerationStatuses.WritingQuestions,
            ReasoningEffort: LlmReasoningEffort.Low)
        {
            SessionLabel = $"Variant {first}–{last}"
        };
        return await LlmGenerationHelper.CompleteWithRepairAsync(
            call.ChatClient,
            completionRequest,
            content => GeneratedQuizDraftParser.ParseVariantChunkDraft(content, call.Source, chunk, expectTitle),
            LlmRepairKind.VariantChunk,
            cancellationToken);
    }

    private sealed record VariantChunkCall(
        ILlmChatClient ChatClient,
        LlmSettings Configured,
        QuizContent Source,
        IReadOnlyList<(int Index, QuestionContent Question)> TextSlots,
        string Prefix,
        string SystemPrompt);

    private static string BuildChunkSystemPrompt(MaterialSession materialSession, string? excerpts)
    {
        return QuizVariantService.BuildSystemPrompt(
            hasMaterials: false,
            materialSession.TeacherInstructions,
            shardAssignment: true,
            excerptsProvided: !string.IsNullOrWhiteSpace(excerpts));
    }

    private static string BuildSharedPrefix(
        QuizContent source,
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots,
        string? excerpts)
    {
        var builder = new StringBuilder();
        builder.Append(QuizVariantService.BuildUserPrompt(
            source.Title,
            textSlots,
            hasMaterials: false,
            shardAssignment: true));
        if (!string.IsNullOrWhiteSpace(excerpts))
        {
            builder.AppendLine();
            builder.AppendLine();
            builder.AppendLine("Materials excerpts read from teacher folder:");
            builder.Append(excerpts.Trim());
        }

        builder.AppendLine();
        builder.Append("Each worker rewrites only its assigned source question numbers. Other source questions are read-only context.");
        return builder.ToString();
    }

    private static List<QuizAuditDraftSlot> MergeSlots(
        QuizContent source,
        IReadOnlyList<(int Index, QuestionContent Question)> imageSlots,
        (string Title, IReadOnlyList<(int Index, QuizAuditDraftSlot Slot)> Slots)[] chunks)
    {
        var slots = new QuizAuditDraftSlot?[source.Questions.Count];
        foreach (var (index, question) in imageSlots)
        {
            slots[index] = new QuizAuditDraftSlot(
                Question: GeneratedQuizParser.CloneWithNewIds(question),
                RawDraft: null,
                TargetType: question.Type,
                Points: question.Points,
                ValidationError: null,
                IsLongOpenTextFailure: false,
                IsPreservedImage: true);
        }

        foreach (var chunk in chunks)
        {
            foreach (var (index, slot) in chunk.Slots)
            {
                slots[index] = slot;
            }
        }

        var result = new List<QuizAuditDraftSlot>(slots.Length);
        for (var index = 0; index < slots.Length; index++)
        {
            result.Add(slots[index]
                ?? throw new QuizGenerationException($"Не удалось собрать вопрос {index + 1}."));
        }

        return result;
    }
}
