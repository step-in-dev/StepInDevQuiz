using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record QuizAuditContext(
    string? Topic = null,
    string? QuestionPlan = null,
    string? MaterialExcerpts = null,
    string? ExistingQuestions = null);

internal sealed record QuizAuditOptions(
    IProgress<LlmToolActivity>? ToolProgress = null,
    string? TeacherInstructions = null,
    IReadOnlyList<QuestionContent?>? SourceByIndex = null,
    Func<int, QuestionContent, bool>? AcceptRewrite = null,
    bool CalibratePoints = false,
    QuizGenerationDifficulty? Difficulty = null,
    QuizAuditContext? Context = null);

internal static class GeneratedQuizAuditor
{
    private static readonly JsonTypeInfo<List<QuizAuditRequestItem>> RequestListTypeInfo =
        CreateRequestListTypeInfo();

    private static JsonTypeInfo<List<QuizAuditRequestItem>> CreateRequestListTypeInfo()
    {
        var options = new JsonSerializerOptions(GeneratedQuizAuditJsonContext.Default.Options)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        return new GeneratedQuizAuditJsonContext(options).ListQuizAuditRequestItem;
    }

    public static async Task<IReadOnlyList<QuestionContent?>> AuditDraftsAsync(
        IReadOnlyList<QuizAuditDraftSlot> slots,
        ILlmChatClient chatClient,
        LlmSettings settings,
        QuizAuditOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(slots);

        var auditSlots = new List<int>();
        var output = new QuestionContent?[slots.Count];
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            output[index] = slot.Question;
            var isAuditable = !slot.IsPreservedImage
                && (slot.Question is not null
                    ? string.IsNullOrWhiteSpace(slot.Question.ImageId)
                    : slot.TargetType is not null);
            if (isAuditable)
            {
                auditSlots.Add(index);
            }
        }

        if (auditSlots.Count == 0)
        {
            return output;
        }

        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(settings);

        var calibratePoints = options?.CalibratePoints == true && options.SourceByIndex is null;
        try
        {
            var configured = settings.Normalized();
            var payload = new List<QuizAuditRequestItem>(auditSlots.Count);
            for (var auditIndex = 0; auditIndex < auditSlots.Count; auditIndex++)
            {
                var slotIndex = auditSlots[auditIndex];
                var source = SourceAt(options?.SourceByIndex, slotIndex);
                // Number by slot position so each item's number matches the
                // "У вопроса N ..." numbering inside any validationError, even
                // when earlier slots are skipped (unknown type, preserved image).
                payload.Add(GeneratedQuizDraftParser.ToRequestItem(slotIndex + 1, slots[slotIndex], source));
            }

            options?.ToolProgress?.Report(LlmToolActivity.Status(LlmGenerationStatuses.CheckingQuestions));
            var systemPrompt = BuildSystemPrompt(options?.TeacherInstructions, calibratePoints);
            var userPrompt = BuildUserPrompt(payload, calibratePoints, options?.Difficulty, options?.Context);
            var content = await CompleteAuditWithRetryAsync(
                chatClient,
                systemPrompt,
                userPrompt,
                configured,
                cancellationToken);

            ApplyResults(output, slots, auditSlots, content, options, calibratePoints);
            return FinishCalibration(output, options, calibratePoints);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return FinishCalibration(output, options, calibratePoints);
        }
    }

    private static async Task<string?> CompleteAuditWithRetryAsync(
        ILlmChatClient chatClient,
        string systemPrompt,
        string userPrompt,
        LlmSettings configured,
        CancellationToken cancellationToken)
    {
        var callOptions = new LlmChatCallOptions(ReasoningEffort: LlmReasoningEffort.Low);
        try
        {
            var first = await chatClient.CompleteJsonAsync(
                systemPrompt, userPrompt, configured, callOptions, cancellationToken);
            if (!string.IsNullOrWhiteSpace(first))
            {
                return first;
            }
        }
        catch (QuizGenerationException ex) when (ex.IsEmptyResponse)
        {
            // Retry once with the same parameters when the model returns empty content.
        }

        return await chatClient.CompleteJsonAsync(
            systemPrompt, userPrompt, configured, callOptions, cancellationToken);
    }

    internal static string BuildSystemPrompt(string? teacherInstructions, bool calibratePoints = false)
    {
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        var calibrationChecklist = calibratePoints
            ? "\n" + GeneratedQuestionPointsRubric.AuditorCalibrationChecklist
            : string.Empty;
        var okTrueReturn = calibratePoints
            ? """only { "number": 1, "ok": true, "tier": "recall" }"""
            : """only { "number": 1, "ok": true }""";
        var okFalseTier = calibratePoints
            ? " \"tier\" classifying the rewritten question,"
            : string.Empty;
        var okTrueJson = calibratePoints
            ? ",\"tier\":\"recall\""
            : string.Empty;
        var rewriteTierJson = calibratePoints
            ? "\"tier\":\"apply\","
            : string.Empty;
        var matchingRewriteTierJson = calibratePoints
            ? "\"tier\":\"recall\","
            : string.Empty;
        return $$$"""
            You audit generated school quiz questions for correctness. Do not wrap it in markdown.

            Audit every question in the list. Reply with a compact minified json object only ({ "results": [...] }).

            Checklist by defect class:
            - Code, logic, formulas, tables, and conceptual consistency (all types): Trace every program, loop, condition, expression, formula, or table step-by-step before verifying the key. Verify acceptedAnswer or every isCorrect flag matches the real result (every true option marked true, every false option false). Verify Diagnose, Disagree, What changed, Apply, and Next step prompts are self-contained and factually consistent with their shown code or steps: the Diagnose code actually contains the described mistake, the correct choice is not already present in the shown steps, and nothing contradicts other questions or topic rules.
            - Open-text prompt vs. answer format: Verify the prompt wording agrees with openTextRule and the actual output. If a program prints multiple lines/values, do not use numeric («ответ числом») unless asking for one specific value (last line, line count, or final variable) — fix the prompt or switch to program-output (<= 5 short lines, unless source pins mode). Also verify the prompt prose does not leak acceptedAnswer or state the expected answer directly. Limits: text 1–2 tokens, numeric one bare number, program-output <= 5 short lines.
            - Order questions: Prompt-leak check — mark ok: false if the prompt contains the complete solved program or the ordered steps themselves, and rewrite the prompt to state only the goal and any given inputs (never put the complete program or ordered steps in the Order prompt). Strict linear data-dependency chain — check every adjacent pair (i, i + 1) and other permutations for a unique valid order; no swappable independent initializations (such as `n = int(input())` and `s = 0`); steps must form a complete working procedure. Natural idiomatic code — mark ok: false on synthetic dependency hacks (`i = n - n`, `i = n // n`, `x = a - a + 1`, `s = n * 0`): `i = n - n` is an artificial trick written only to fake a dependency. Rewrite using a variable already given in the prompt or a naturally single-variable countdown loop, instead of contorted syntax. Code indentation — mark ok: false if nested code lacks leading spaces (4/level Python, 2/level Pascal, before backticks) or wrong depth.
            - Matching questions: Verify every pair is accurate and terms/meanings are distinct. Mark ok: false if a term is not a concise term/symbol/named concept, a meaning restates it or is only position, or overlap gives the match away without knowing the topic.
            - Choice quality & grounding: Mark ok: false if the correct choice is conspicuously longer/more detailed than distractors, a single-choice item has two defensible answers, or one question reveals another's answer. When topic, question plan, materials excerpts, or existing questions are given, keep facts/terms grounded in them and do not duplicate existing questions.
            - Rewrite formatting: Use backticks for inline code, fenced blocks (`python`, `pascal`, or plain) for multi-line code, pipe tables in prompts only (never in choice text, order steps, or matching terms/meanings), Order steps one line (keep leading spaces before backticks for nested code: 4/level Python, 2/level Pascal), and no isCorrect/acceptedAnswer on order/matching.{{{calibrationChecklist}}}

            {{{GeneratedQuizWritingRules.DomainPedagogyRules}}}
            - Rewrite questions that break these rules.

            Output contract:
            - Items carrying a "validationError" failed structural validation and MUST return "ok": false with a valid full replacement fixing that error (plus any logic/content defects).
            - When a question is correct, return {{{okTrueReturn}}}.
            - When a question has a bug, return number, "ok": false, a short "reason",{{{okFalseTier}}} and the full replacement fields for that same type: open-text uses "prompt" and "acceptedAnswer", plus "openTextRule" — always include "openTextRule" for numeric, program-output, or non-default options even if unchanged (omitting keeps the original; send {"mode":"text"} only to reset to plain text). single-choice, multiple-choice, order, and matching use "prompt" and "choices" matching that type's schema.
            - Replacement bounds: `order` 3–5 steps, `matching` 3–6 pairs of `{ "text", "match" }`, choice questions at least 3 choices (`single-choice` exactly one true, `multiple-choice` at least one true).
            - Keep the same type, topic, difficulty, and language; do not introduce constructs foreign to the topic. Order rewrites may move an input into the prompt or use a single-variable loop in the same language.
            - When source is present (variant mode), keep the same openTextRule mode as the question/source and do not rewrite back to source.

            Output compact minified JSON on a single line without indentation or extra whitespace outside string values (keep `\n` inside string values for code fences, tables, and multi-line output).

            JSON shape:
            {"results":[
            {"number":1,"ok":true{{{okTrueJson}}}},
            {"number":2,"ok":false,"reason":"A program prints four lines, not one number.",{{{rewriteTierJson}}}"prompt":"...","acceptedAnswer":"1\n2\n3\n4","openTextRule":{"mode":"program-output"}},
            {"number":3,"ok":false,"reason":"A step uses `i = n - n` only to fake a dependency.",{{{rewriteTierJson}}}"prompt":"...","choices":[{"text":"..."},{"text":"..."},{"text":"..."}]},
            {"number":4,"ok":false,"reason":"Descriptive term.",{{{matchingRewriteTierJson}}}"prompt":"...","choices":[{"text":"...","match":"..."},{"text":"...","match":"..."},{"text":"...","match":"..."}]}
            ]}{{{teacherBlock}}}
            """;
    }

    private static string BuildUserPrompt(
        List<QuizAuditRequestItem> payload,
        bool calibratePoints = false,
        QuizGenerationDifficulty? difficulty = null,
        QuizAuditContext? context = null)
    {
        var json = JsonSerializer.Serialize(payload, RequestListTypeInfo);
        var builder = new StringBuilder();
        builder.Append("Audit the questions below. Return a json object with a results array. Use the same number as in this list.\n");
        if (calibratePoints)
        {
            builder.Append('\n')
                .Append(GeneratedQuestionPointsRubric.AuditorDifficultyConstraint(difficulty))
                .Append('\n');
        }

        AppendContextSection(builder, "Topic and focus:", context?.Topic);
        AppendContextSection(
            builder,
            "Question plan (intended form and focus; keep each item's current type from Questions to audit):",
            context?.QuestionPlan);
        AppendContextSection(
            builder,
            "Materials excerpts read from teacher folder (verify terminology, notation, and facts against these):",
            context?.MaterialExcerpts);
        AppendContextSection(
            builder,
            "Existing quiz context (read-only; do not audit these, do not duplicate them, and do not leak their answers):",
            context?.ExistingQuestions);

        builder.Append("\nQuestions to audit:\n");
        builder.Append(json);
        return builder.ToString();
    }

    private static void AppendContextSection(StringBuilder builder, string heading, string? body)
    {
        var trimmed = body?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return;
        }

        builder.Append('\n')
            .Append(heading)
            .Append('\n')
            .Append(trimmed)
            .Append('\n');
    }

    private static void ApplyResults(
        QuestionContent?[] output,
        IReadOnlyList<QuizAuditDraftSlot> slots,
        List<int> auditSlots,
        string? content,
        QuizAuditOptions? options,
        bool calibratePoints)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        var json = GeneratedQuizParser.StripMarkdownFence(content);
        var document = JsonSerializer.Deserialize(
            json,
            GeneratedQuizAuditJsonContext.Default.QuizAuditResponseDocument);
        if (document?.Results is null || document.Results.Count == 0)
        {
            return;
        }

        var auditable = new HashSet<int>(auditSlots);
        foreach (var result in document.Results)
        {
            ApplyResult(result, output, slots, auditable, options, calibratePoints);
        }
    }

    private static QuestionContent?[] FinishCalibration(
        QuestionContent?[] output,
        QuizAuditOptions? options,
        bool calibratePoints)
    {
        if (!calibratePoints)
        {
            return output;
        }

        for (var index = 0; index < output.Length; index++)
        {
            if (output[index] is not { } question)
            {
                continue;
            }

            var points = GeneratedQuestionPointsRubric.ApplyGuardrails(
                question.Points,
                question,
                options?.Difficulty);
            if (points != question.Points)
            {
                output[index] = question with { Points = points };
            }
        }

        return output;
    }

    private static void ApplyResult(
        QuizAuditResultDocument? result,
        QuestionContent?[] output,
        IReadOnlyList<QuizAuditDraftSlot> slots,
        HashSet<int> auditable,
        QuizAuditOptions? options,
        bool calibratePoints)
    {
        if (result is null || result.Number < 1)
        {
            return;
        }

        var slotIndex = result.Number - 1;
        if ((uint)slotIndex >= (uint)slots.Count || !auditable.Contains(slotIndex))
        {
            return;
        }

        if (result.Ok == true)
        {
            TryCalibrateExisting(output, slotIndex, result.Tier, options, calibratePoints);
            return;
        }

        if (result.Ok != false)
        {
            return;
        }

        var slot = slots[slotIndex];
        var source = SourceAt(options?.SourceByIndex, slotIndex);
        if (!TryRewrite(result, slot, source, slotIndex, out var candidate))
        {
            return;
        }

        if (options?.AcceptRewrite is not null && !options.AcceptRewrite(slotIndex, candidate))
        {
            return;
        }

        if (calibratePoints
            && GeneratedQuestionPointsRubric.TryResolvePoints(result.Tier, candidate, options?.Difficulty) is { } calibrated)
        {
            candidate = candidate with { Points = calibrated };
        }

        output[slotIndex] = candidate;
    }

    private static void TryCalibrateExisting(
        QuestionContent?[] output,
        int slotIndex,
        string? rawTier,
        QuizAuditOptions? options,
        bool calibratePoints)
    {
        if (!calibratePoints || output[slotIndex] is not { } existing)
        {
            return;
        }

        if (GeneratedQuestionPointsRubric.TryResolvePoints(rawTier, existing, options?.Difficulty) is { } calibrated)
        {
            output[slotIndex] = existing with { Points = calibrated };
        }
    }

    private static bool TryRewrite(
        QuizAuditResultDocument result,
        QuizAuditDraftSlot slot,
        QuestionContent? source,
        int questionIndex,
        [NotNullWhen(true)] out QuestionContent? rewritten)
    {
        var targetType = slot.TargetType ?? slot.Question!.Type;
        var originalQuestion = slot.Question;
        rewritten = originalQuestion;
        var prompt = result.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            return false;
        }

        var isOpenText = targetType == QuestionType.OpenText;
        if (isOpenText && result.Choices is { Count: > 0 })
        {
            return false;
        }

        if (!isOpenText && (result.Choices is null || result.Choices.Any(choice => choice is null)))
        {
            return false;
        }

        try
        {
            var enforcedRule = isOpenText && source is not null
                ? QuizVariantService.PreserveOpenTextRule(source)
                : null;
            var (maxLines, maxChars) = isOpenText && source is not null
                ? QuizVariantService.ProgramOutputLimits(source)
                : (GeneratedOpenTextParser.MaxGeneratedProgramOutputLines,
                    GeneratedOpenTextParser.MaxGeneratedProgramOutputChars);
            var parseEnforcedRule = EnforcedRuleForParse(
                targetType,
                originalQuestion,
                slot.RawDraft,
                source,
                result,
                enforcedRule);
            var document = new GeneratedQuestionDocument
            {
                Prompt = prompt,
                Type = GeneratedQuizParser.ToJsonTypeName(targetType),
                AcceptedAnswer = isOpenText ? result.AcceptedAnswer : null,
                OpenTextRule = isOpenText ? result.OpenTextRule : null,
                Choices = isOpenText ? null : result.Choices
            };
            var parsed = GeneratedQuizParser.ToQuestion(
                document,
                questionIndex,
                assignPoints: false,
                dropLongOpenText: false,
                enforcedOpenTextRule: parseEnforcedRule,
                maxProgramOutputLines: maxLines,
                maxProgramOutputChars: maxChars);
            if (parsed is null || parsed.Type != targetType)
            {
                return false;
            }

            rewritten = parsed with
            {
                Points = slot.Points,
                OpenTextRule = source is not null && isOpenText ? enforcedRule : parsed.OpenTextRule
            };
            return true;
        }
        catch (QuizGenerationException)
        {
            return false;
        }
    }

    private static OpenTextRule? EnforcedRuleForParse(
        QuestionType targetType,
        QuestionContent? originalQuestion,
        GeneratedQuestionDocument? rawDraft,
        QuestionContent? source,
        QuizAuditResultDocument result,
        OpenTextRule? enforcedRule)
    {
        if (targetType != QuestionType.OpenText)
        {
            return null;
        }

        if (source is not null)
        {
            return enforcedRule ?? new OpenTextRule();
        }

        if (result.OpenTextRule is not null)
        {
            return null;
        }

        if (originalQuestion is not null)
        {
            var answerUnchanged = string.Equals(
                result.AcceptedAnswer?.Trim(),
                originalQuestion.AcceptedAnswer,
                StringComparison.Ordinal);
            return answerUnchanged
                ? originalQuestion.OpenTextRule ?? new OpenTextRule()
                : QuizVariantService.PreserveOpenTextRule(originalQuestion) ?? new OpenTextRule();
        }

        var draftRule = GeneratedOpenTextParser.TryParseRuleForDraft(rawDraft?.OpenTextRule);
        return draftRule ?? new OpenTextRule();
    }

    private static QuestionContent? SourceAt(
        IReadOnlyList<QuestionContent?>? sourceByIndex,
        int questionIndex)
    {
        if (sourceByIndex is null
            || (uint)questionIndex >= (uint)sourceByIndex.Count)
        {
            return null;
        }

        return sourceByIndex[questionIndex];
    }
}
