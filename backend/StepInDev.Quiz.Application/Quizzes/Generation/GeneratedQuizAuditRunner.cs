using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class GeneratedQuizAuditRunner
{
    public static async Task<IReadOnlyList<QuestionContent?>> RunAsync(
        IReadOnlyList<QuizAuditDraftSlot> slots,
        List<int> auditSlots,
        QuestionContent?[] output,
        ILlmChatClient chatClient,
        LlmSettings settings,
        QuizAuditOptions? options,
        CancellationToken cancellationToken)
    {
        var calibratePoints = options?.CalibratePoints == true && options.SourceByIndex is null;
        try
        {
            var configured = settings.Normalized();
            var payload = BuildPayload(slots, auditSlots, options);
            options?.ToolProgress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.CheckingQuestions));
            var systemPrompt = GeneratedQuizAuditor.BuildSystemPrompt(options?.TeacherInstructions, calibratePoints);
            var userPrompt = GeneratedQuizAuditor.BuildUserPrompt(
                payload,
                calibratePoints,
                options?.Difficulty,
                options?.Context);
            var run = new AuditRun
            {
                Slots = slots,
                AuditSlots = auditSlots,
                Output = output,
                ChatClient = chatClient,
                Configured = configured,
                Options = options,
                SystemPrompt = systemPrompt,
                BaseUserPrompt = userPrompt,
                CalibratePoints = calibratePoints
            };

            if (auditSlots.Count < QuizShardPartitioner.AuditShardThreshold)
            {
                var content = await GeneratedQuizAuditCompletion.CompleteWithRetryAsync(
                    chatClient,
                    systemPrompt,
                    userPrompt,
                    configured,
                    cancellationToken,
                    "Audit");
                GeneratedQuizAuditor.ApplyResults(output, slots, auditSlots, content, options, calibratePoints);
                return GeneratedQuizAuditor.FinishCalibration(output, options, calibratePoints);
            }

            await RunShardedAsync(run, cancellationToken);
            return GeneratedQuizAuditor.FinishCalibration(output, options, calibratePoints);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return GeneratedQuizAuditor.FinishCalibration(output, options, calibratePoints);
        }
    }

    private static List<QuizAuditRequestItem> BuildPayload(
        IReadOnlyList<QuizAuditDraftSlot> slots,
        List<int> auditSlots,
        QuizAuditOptions? options)
    {
        var payload = new List<QuizAuditRequestItem>(auditSlots.Count);
        for (var auditIndex = 0; auditIndex < auditSlots.Count; auditIndex++)
        {
            var slotIndex = auditSlots[auditIndex];
            var source = GeneratedQuizAuditor.SourceAt(options?.SourceByIndex, slotIndex);
            payload.Add(GeneratedQuizDraftParser.ToRequestItem(slotIndex + 1, slots[slotIndex], source));
        }

        return payload;
    }

    private static async Task RunShardedAsync(AuditRun run, CancellationToken cancellationToken)
    {
        var ranges = QuizShardPartitioner.Partition(run.AuditSlots.Count, QuizShardPartitioner.AuditChunkSize);
        await QuizShardPartitioner.RunBoundedAsync(
            ranges,
            async (range, _, token) =>
            {
                await RunChunkAsync(run, range, token);
                return 0;
            },
            QuizShardPartitioner.MaxConcurrency,
            cancellationToken);
    }

    private static async Task RunChunkAsync(
        AuditRun run,
        (int StartIndex, int Count) range,
        CancellationToken cancellationToken)
    {
        var chunkSlots = run.AuditSlots.GetRange(range.StartIndex, range.Count);
        var first = chunkSlots[0] + 1;
        var last = chunkSlots[^1] + 1;
        var numbers = string.Join(", ", chunkSlots.Select(index => index + 1));
        var userPrompt = run.BaseUserPrompt
            + "\n\nAudit scope: audit ONLY question numbers ["
            + numbers
            + "] from the list above (other questions are read-only context for duplicate, answer-leak, and tier-consistency checks). If a scoped question duplicates a lower-numbered question, rewrite only the higher-numbered one. Return results ONLY for those numbers.";
        try
        {
            var content = await GeneratedQuizAuditCompletion.CompleteWithRetryAsync(
                run.ChatClient,
                run.SystemPrompt,
                userPrompt,
                run.Configured,
                cancellationToken,
                $"Audit {first}–{last}");
            GeneratedQuizAuditor.ApplyResults(
                run.Output,
                run.Slots,
                chunkSlots,
                content,
                run.Options,
                run.CalibratePoints);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Keep drafts and successful sibling chunks when one audit shard fails.
        }
    }

    private sealed class AuditRun
    {
        public required IReadOnlyList<QuizAuditDraftSlot> Slots { get; init; }

        public required List<int> AuditSlots { get; init; }

        public required QuestionContent?[] Output { get; init; }

        public required ILlmChatClient ChatClient { get; init; }

        public required LlmSettings Configured { get; init; }

        public QuizAuditOptions? Options { get; init; }

        public required string SystemPrompt { get; init; }

        public required string BaseUserPrompt { get; init; }

        public required bool CalibratePoints { get; init; }
    }
}
