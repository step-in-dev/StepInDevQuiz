using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record QuizAuditOptions(
    IProgress<LlmToolActivity>? ToolProgress = null,
    string? TeacherInstructions = null,
    IReadOnlyList<QuestionContent?>? SourceByIndex = null,
    Func<int, QuestionContent, bool>? AcceptRewrite = null);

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

    public static async Task<IReadOnlyList<QuestionContent>> AuditAsync(
        IReadOnlyList<QuestionContent> questions,
        ILlmChatClient chatClient,
        LlmSettings settings,
        QuizAuditOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(questions);

        var slots = new List<QuizAuditDraftSlot>(questions.Count);
        foreach (var question in questions)
        {
            slots.Add(new QuizAuditDraftSlot(
                Question: question,
                RawDraft: null,
                TargetType: question.Type,
                Points: question.Points,
                ValidationError: null,
                IsLongOpenTextFailure: false,
                IsPreservedImage: false));
        }

        var audited = await AuditDraftsAsync(slots, chatClient, settings, options, cancellationToken);
        var result = new QuestionContent[questions.Count];
        for (var index = 0; index < questions.Count; index++)
        {
            result[index] = audited[index] ?? questions[index];
        }

        return result;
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
            var content = await chatClient.CompleteJsonAsync(
                BuildSystemPrompt(options?.TeacherInstructions),
                BuildUserPrompt(payload),
                configured,
                new LlmChatCallOptions(ReasoningEffort: LlmReasoningEffort.Low),
                cancellationToken);

            ApplyResults(output, slots, auditSlots, content, options);
            return output;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return output;
        }
    }

    internal static string BuildSystemPrompt(string? teacherInstructions)
    {
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        return $$"""
            You audit generated school quiz questions for correctness. Do not wrap it in markdown.

            Audit every question in the list. Reply with a compact minified json object only ({ "results": [...] }).

            Checklist by defect class:
            - Code, logic, formulas, tables, and conceptual consistency (all types): Trace every program, loop, condition, expression, formula, or table step-by-step before verifying the key. Verify acceptedAnswer or every isCorrect flag matches the real result. Verify single-choice has exactly one true option and multiple-choice marks every true option true and every false option false. Verify Diagnose, Disagree, What changed, Apply, and Next step prompts are self-contained and factually consistent with their shown code or steps: the Diagnose code actually contains the described mistake, the correct choice is not already present in the shown steps, and nothing contradicts other questions or topic rules.
            - Open-text prompt vs. answer format: Verify the prompt wording agrees with openTextRule and the actual output. If a program prints multiple lines or values, do not ask for a single number («ответ числом» / numeric) unless the prompt asks for one specific number (such as the last printed value, count of printed lines, or final value of a variable) — either fix the prompt to ask for that single number, or switch to program-output with the exact printed output (up to 5 short lines, unless source pins the mode). Also verify the prompt prose does not leak acceptedAnswer or state the expected answer directly. Text mode answers are 1–2 tokens, numeric mode is one bare number, and program-output mode is at most 5 short lines.
            - Order questions: Prompt-leak check — mark ok: false if the prompt contains the complete solved program or the ordered steps themselves, and rewrite the prompt to state only the goal and any given inputs (never put the complete program or ordered steps in the Order prompt). Strict linear data-dependency chain — check every adjacent pair (i, i + 1) and other permutations for a unique valid order; no swappable independent initializations (such as `n = int(input())` and `s = 0`); steps must form a complete working procedure. Natural idiomatic code — mark ok: false on synthetic dependency hacks (`i = n - n`, `i = n // n`, `x = a - a + 1`, `s = n * 0`): `i = n - n` is an artificial trick written only to fake a dependency. Rewrite using a variable already given in the prompt or a naturally single-variable countdown loop, instead of contorted syntax.
            - Matching questions: Verify every term accurately matches its meaning, terms and meanings are distinct, and no meaning restates its term.
            - Rewrite formatting: Use backticks for inline code, fenced blocks (`python`, `pascal`, or plain) for multi-line code, pipe tables in prompts only (never in choice text, order steps, or matching terms/meanings), Order steps one line without indentation, and no isCorrect/acceptedAnswer on order/matching.

            Output contract:
            - Items carrying a "validationError" failed structural validation and MUST return "ok": false with a valid full replacement fixing that error (plus any logic/content defects).
            - When a question is correct, return only { "number": 1, "ok": true }.
            - When a question has a bug, return number, "ok": false, a short "reason", and the full replacement fields for that same type: open-text uses "prompt" and "acceptedAnswer", plus "openTextRule" whenever the question uses numeric, program-output, or any non-default option — always include "openTextRule" in those cases, do not omit it just because it did not change. If you omit "openTextRule", the original rule is kept; send "openTextRule": { "mode": "text" } only when intentionally resetting the question to a plain text answer. single-choice, multiple-choice, order, and matching use "prompt" and "choices" matching that type's schema.
            - Replacement bounds: `order` 3–5 steps, `matching` 3–6 pairs of `{ "text", "match" }`, choice questions at least 3 choices (`single-choice` exactly one true, `multiple-choice` at least one true).
            - Keep the same type, topic, difficulty, and language; do not introduce constructs foreign to the topic. For Order rewrites, switching to a given input variable in the prompt or a single-variable loop using the same language constructs is explicitly allowed to avoid synthetic hacks.
            - When source is present (variant mode), keep the same openTextRule mode as the question/source and do not rewrite back to source.

            Output compact minified JSON on a single line without indentation or extra whitespace outside string values (keep `\n` inside string values for code fences, tables, and multi-line output).

            JSON shape:
            {
              "results": [
                { "number": 1, "ok": true },
                {
                  "number": 2,
                  "ok": false,
                  "reason": "The program prints four lines, so a single number is not the whole output.",
                  "prompt": "...",
                  "acceptedAnswer": "1\n2\n3\n4",
                  "openTextRule": { "mode": "program-output" }
                },
                {
                  "number": 3,
                  "ok": false,
                  "reason": "A step uses `i = n - n` only to fake a dependency.",
                  "prompt": "...",
                  "choices": [
                    { "text": "..." },
                    { "text": "..." },
                    { "text": "..." }
                  ]
                }
              ]
            }{{teacherBlock}}
            """;
    }

    private static string BuildUserPrompt(List<QuizAuditRequestItem> payload)
    {
        var json = JsonSerializer.Serialize(payload, RequestListTypeInfo);
        return $"""
            Audit the questions below. Return a json object with a results array. Use the same number as in this list.

            {json}
            """;
    }

    private static void ApplyResults(
        QuestionContent?[] output,
        IReadOnlyList<QuizAuditDraftSlot> slots,
        List<int> auditSlots,
        string? content,
        QuizAuditOptions? options)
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
            if (result is null
                || result.Ok != false
                || result.Number < 1)
            {
                continue;
            }

            var slotIndex = result.Number - 1;
            if ((uint)slotIndex >= (uint)slots.Count || !auditable.Contains(slotIndex))
            {
                continue;
            }
            var slot = slots[slotIndex];
            if (slot.TargetType is null && slot.Question is null)
            {
                continue;
            }

            var source = SourceAt(options?.SourceByIndex, slotIndex);
            if (!TryRewrite(result, slot, source, slotIndex, out var candidate))
            {
                continue;
            }

            if (options?.AcceptRewrite is not null && !options.AcceptRewrite(slotIndex, candidate))
            {
                continue;
            }

            output[slotIndex] = candidate;
        }
    }

    private static bool TryRewrite(
        QuizAuditResultDocument result,
        QuizAuditDraftSlot slot,
        QuestionContent? source,
        int questionIndex,
        out QuestionContent rewritten)
    {
        var targetType = slot.TargetType ?? slot.Question!.Type;
        var originalQuestion = slot.Question;
        rewritten = originalQuestion!;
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
