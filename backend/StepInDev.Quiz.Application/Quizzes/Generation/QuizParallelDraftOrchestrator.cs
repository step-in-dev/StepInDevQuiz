using System.Text;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed class QuizParallelDraftRequest
{
    public required string Topic { get; init; }

    public required int QuestionCount { get; init; }

    public required QuizGenerationDifficulty Difficulty { get; init; }

    public required QuizGenerationQuestionTypes QuestionTypes { get; init; }

    public required bool AssignPoints { get; init; }

    public required bool IncludeTitle { get; init; }

    public string? ExistingContext { get; init; }

    public QuizGenerationQuestionTypes AlreadyPresentOnceTypes { get; init; }

    public string? ExtraAudienceRule { get; init; }

    public bool MatchingAtMostOnce { get; init; } = true;
}

internal sealed record QuizParallelDraftResult(
    string Title,
    IReadOnlyList<QuizAuditDraftSlot> Slots,
    string? MaterialExcerpts);

internal static class QuizParallelDraftOrchestrator
{
    public static async Task<QuizParallelDraftResult> DraftAsync(
        ILlmChatClient chatClient,
        LlmSettings configured,
        MaterialSession materialSession,
        QuizParallelDraftRequest request,
        IProgress<LlmToolActivity>? toolProgress,
        CancellationToken cancellationToken)
    {
        var blueprint = await QuizBlueprintPlanner.PlanAsync(
            chatClient,
            configured,
            materialSession,
            new QuizBlueprintPlannerRequest
            {
                Topic = request.Topic,
                QuestionCount = request.QuestionCount,
                Difficulty = request.Difficulty,
                QuestionTypes = request.QuestionTypes,
                AssignPoints = request.AssignPoints,
                IncludeTitle = request.IncludeTitle,
                ExistingContext = request.ExistingContext,
                AlreadyPresentOnceTypes = request.AlreadyPresentOnceTypes
            },
            toolProgress,
            cancellationToken);

        var excerpts = materialSession.HasMaterials
            ? materialSession.FormatDraftExcerpts(blueprint.MaterialFiles)
            : null;
        var prefix = BuildSharedUserPrefix(request, blueprint, excerpts);
        var systemPrompt = BuildChunkSystemPrompt(request, materialSession, excerpts);
        toolProgress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.WritingQuestions));

        var ranges = QuizShardPartitioner.Partition(
            request.QuestionCount,
            QuizShardPartitioner.DraftChunkSize(request.QuestionCount));
        var chunkSlots = await QuizShardPartitioner.RunBoundedFailFastAsync(
            ranges,
            (range, _, token) => DraftChunkAsync(
                chatClient,
                configured,
                request,
                systemPrompt,
                prefix,
                range,
                token),
            QuizShardPartitioner.MaxConcurrency,
            cancellationToken);

        var slots = new List<QuizAuditDraftSlot>(request.QuestionCount);
        foreach (var chunk in chunkSlots)
        {
            slots.AddRange(chunk);
        }

        return new QuizParallelDraftResult(blueprint.Title, slots, excerpts);
    }

    private static async Task<IReadOnlyList<QuizAuditDraftSlot>> DraftChunkAsync(
        ILlmChatClient chatClient,
        LlmSettings configured,
        QuizParallelDraftRequest request,
        string systemPrompt,
        string prefix,
        (int StartIndex, int Count) range,
        CancellationToken cancellationToken)
    {
        var start = range.StartIndex + 1;
        var end = range.StartIndex + range.Count;
        var userPrompt = prefix
            + "\n\nAssignment: write ONLY questions "
            + start
            + " to "
            + end
            + " ("
            + range.Count
            + " questions) in order, matching their form, type, target tier, and focus from the blueprint above. Return { \"questions\": [...] } with exactly "
            + range.Count
            + " questions. Do not duplicate or reveal answers to any other slot.";
        var completionRequest = new LlmCompletionRequest(
            systemPrompt,
            userPrompt,
            configured,
            Tools: null,
            ToolProgress: null,
            WritingStatus: LlmGenerationStatuses.WritingQuestions,
            ReasoningEffort: LlmReasoningEffort.Low)
        {
            SessionLabel = $"Draft {start}–{end}"
        };

        return await LlmGenerationHelper.CompleteWithRepairAsync(
            chatClient,
            completionRequest,
            content => GeneratedQuizDraftParser.ParseChunkDraft(
                content,
                range.StartIndex,
                range.Count,
                request.AssignPoints),
            LlmRepairKind.QuizChunk,
            cancellationToken);
    }

    private static string BuildChunkSystemPrompt(
        QuizParallelDraftRequest request,
        MaterialSession materialSession,
        string? excerpts)
    {
        var extra = request.ExtraAudienceRule;
        if (!string.IsNullOrWhiteSpace(excerpts))
        {
            const string grounding =
                "- Names, terms, notation, commands, and wording come from the materials excerpts in the user message. Do not replace them with a synonym from another book or another tool.";
            extra = string.IsNullOrWhiteSpace(extra) ? grounding : extra.Trim() + "\n" + grounding;
        }

        return QuizGenerationService.BuildSystemPrompt(
            hasMaterials: false,
            materialSession.TeacherInstructions,
            request.AssignPoints,
            includeTitle: false,
            extraAudienceRule: extra,
            matchingAtMostOnce: request.MatchingAtMostOnce,
            additionalQuestions: !request.IncludeTitle)
            .Replace(
                QuizGenerationService.FollowQuestionPlanRule,
                QuizGenerationService.FollowBlueprintPlanRule,
                StringComparison.Ordinal)
            .Replace(
                QuizGenerationService.ReturnRequestedCountRule,
                QuizGenerationService.ReturnAssignedCountRule,
                StringComparison.Ordinal);
    }

    private static string BuildSharedUserPrefix(
        QuizParallelDraftRequest request,
        QuizBlueprint blueprint,
        string? excerpts)
    {
        var questionTypes = request.IncludeTitle
            ? request.QuestionTypes
            : QuizQuestionPlan.TypesAnnouncedInUserPrompt(
                request.QuestionTypes,
                request.AlreadyPresentOnceTypes);
        var plan = FormatBlueprintPlan(request, blueprint);
        var builder = new StringBuilder();
        builder.Append(QuizGenerationService.FormatShardDraftHeader(
            new QuizGenerationUserPromptSpec(
                request.Difficulty,
                questionTypes,
                request.QuestionCount,
                HasMaterials: false,
                request.AssignPoints,
                MaterialFilesSummary: null)));
        builder.AppendLine();
        if (!string.IsNullOrWhiteSpace(excerpts))
        {
            builder.AppendLine();
            builder.AppendLine("Materials excerpts read from teacher folder:");
            builder.AppendLine(excerpts.Trim());
        }

        if (!string.IsNullOrWhiteSpace(request.ExistingContext))
        {
            builder.AppendLine();
            builder.AppendLine(request.ExistingContext.Trim());
        }

        builder.AppendLine();
        if (request.IncludeTitle)
        {
            builder.AppendLine("Topic and focus:");
        }
        else
        {
            builder.AppendLine("Additional focus from the teacher:");
        }

        builder.AppendLine(request.Topic);
        builder.AppendLine();
        builder.AppendLine("Full quiz blueprint (write only the assigned slots; other slots are read-only context):");
        builder.Append(plan);
        builder.AppendLine();
        builder.Append("Each worker writes only its assigned question numbers. Do not return questions outside that assignment.");
        return builder.ToString();
    }

    private static string FormatBlueprintPlan(QuizParallelDraftRequest request, QuizBlueprint blueprint)
    {
        var plan = QuizQuestionPlan.BuildQuestionPlan(
            request.QuestionCount,
            request.QuestionTypes,
            request.AlreadyPresentOnceTypes,
            request.Difficulty,
            request.AssignPoints);
        var lines = plan.Split('\n');
        var builder = new StringBuilder();
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
            {
                builder.Append('\n');
            }

            builder.Append(lines[index]);
            if (index < blueprint.SlotFocuses.Count)
            {
                builder.Append(" — ").Append(blueprint.SlotFocuses[index]);
            }
        }

        return builder.ToString();
    }
}
