using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record QuizBlueprint(
    string Title,
    IReadOnlyList<string> SlotFocuses,
    IReadOnlyList<string> MaterialFiles);

internal sealed class QuizBlueprintPlannerRequest
{
    public required string Topic { get; init; }

    public required int QuestionCount { get; init; }

    public required QuizGenerationDifficulty Difficulty { get; init; }

    public required QuizGenerationQuestionTypes QuestionTypes { get; init; }

    public required bool AssignPoints { get; init; }

    public required bool IncludeTitle { get; init; }

    public string? ExistingContext { get; init; }

    public QuizGenerationQuestionTypes AlreadyPresentOnceTypes { get; init; }
}

internal static class QuizBlueprintPlanner
{
    private const string QuestionFormPlanningRules = """
        Question form planning:
        - Predict: concrete value, count, or final state the student must trace; multiple Predict slots must test different outcomes/mechanics (e.g., painted count, remaining unpainted count, final position, or a 0-iteration edge — never two plain step-count corridors differing only by direction).
        - Order: short code/procedure with one strictly unique linear order (name pre-existing setup/imports and exact goal; never prose execution-trace steps like "check → true → execute → check again"; multiple Order slots must use distinct structures, not the same loop mirrored in another direction).
        - Diagnose: one concrete bug in short code/steps; each Diagnose slot must test a different mistake class (e.g., missing indentation, missing colon, wrong condition/direction, missing parentheses, or off-by-one/missing post-loop action).
        - Next step: concrete goal plus correct steps already written, asking for the single next command/statement (do not repeat the same next command across slots).
        - Apply: a fresh scenario where the answer is the fitting rule, condition, or construct — not choosing among four near-identical full programs (reserve full-program comparison for Choose the one that works).
        - Choose the one that works: unambiguous initial state and bounds; for multiple-choice, plan two or more genuinely valid approaches without unrequested side effects (e.g., extra paint() on a movement-only goal).
        - Fill the gap: one missing token (keyword, symbol, operator, or command name), keeping surrounding punctuation consistent with the blank (never show ___() when the expected token already includes ()).
        - What changed: two concrete short versions differing by one detail, asking how the second result differs from the first (use a different change per slot).
        - Disagree: two concrete claims about a specific short program/trace with a decidable numerical or state outcome matching its target tier — not an abstract definition question ("checked once vs every time").
        - Matching: real terms/commands/symbols spanning diverse roles from the topic (respecting difficulty pair counts: 3–4 Easy, 4–5 On-level, 5–6 Challenge — do not restrict to one narrow subset when multiple kinds exist).
        - Define: one key term and its meaning.
        """;

    public static async Task<QuizBlueprint> PlanAsync(
        ILlmChatClient chatClient,
        LlmSettings configured,
        MaterialSession materialSession,
        QuizBlueprintPlannerRequest request,
        IProgress<LlmToolActivity>? toolProgress,
        CancellationToken cancellationToken)
    {
        var completionRequest = new LlmCompletionRequest(
            BuildSystemPrompt(request, materialSession),
            BuildUserPrompt(request, materialSession),
            configured,
            materialSession.Tools,
            toolProgress,
            LlmGenerationStatuses.PlanningQuiz,
            LlmReasoningEffort.Low)
        {
            SessionLabel = "Blueprint"
        };

        return await LlmGenerationHelper.CompleteWithRepairAsync(
            chatClient,
            completionRequest,
            content => Parse(content, request.QuestionCount, request.IncludeTitle),
            LlmRepairKind.Blueprint,
            cancellationToken);
    }

    internal static QuizBlueprint Parse(string? content, int questionCount, bool includeTitle)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        QuizBlueprintDocument document;
        try
        {
            document = JsonSerializer.Deserialize(
                    LlmGenerationHelper.StripMarkdownFence(content),
                    QuizBlueprintJsonContext.Default.QuizBlueprintDocument)
                ?? throw new QuizGenerationException("Модель не вернула план теста.");
        }
        catch (JsonException ex)
        {
            throw new QuizGenerationException("Модель вернула некорректный JSON.", ex);
        }

        var title = document.Title?.Trim() ?? string.Empty;
        if (includeTitle && title.Length == 0)
        {
            throw new QuizGenerationException("У сгенерированного теста нет названия.");
        }

        var focuses = MapFocuses(document.Slots, questionCount);
        var files = (document.MaterialFiles ?? [])
            .Select(file => file?.Trim() ?? string.Empty)
            .Where(file => file.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new QuizBlueprint(title, focuses, files);
    }

    private static List<string> MapFocuses(List<QuizBlueprintSlotDocument>? slots, int questionCount)
    {
        if (slots is null || slots.Count == 0)
        {
            throw new QuizGenerationException("В плане теста должен быть фокус для каждого вопроса.");
        }

        var mapped = new string?[questionCount];
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            var number = slot?.Number is > 0 ? slot.Number.Value : index + 1;
            if (number < 1 || number > questionCount)
            {
                continue;
            }

            var focus = slot?.Focus?.Trim() ?? string.Empty;
            if (focus.Length > 0)
            {
                mapped[number - 1] = focus;
            }
        }

        var focuses = new List<string>(questionCount);
        for (var index = 0; index < questionCount; index++)
        {
            if (string.IsNullOrWhiteSpace(mapped[index]))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} в плане нет фокуса.");
            }

            focuses.Add(mapped[index]!);
        }

        return focuses;
    }

    private static string BuildSystemPrompt(QuizBlueprintPlannerRequest request, MaterialSession materialSession)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules(
            "stop calling tools and write the blueprint from the topic directly");
        var intro = materialSession.HasMaterials
            ? $"""
            You plan a school quiz from a teacher-supplied materials folder.

            {MaterialPromptGuidance.ToolCatalogBlock}

            {searchRules}
            When that text is enough, reply with the blueprint json only. Do not wrap it in markdown.
            """
            : """
            You plan a school quiz. Reply with a json object only.
            """;
        var titleRule = request.IncludeTitle
            ? "- title must be a short non-empty quiz title."
            : "- Do not include a title field.";
        var languageRule = request.IncludeTitle
            ? "- Write the title and each focus in the same language as the topic."
            : "- Write each focus in the same language as the existing quiz and the additional focus.";
        var dedupRule = string.IsNullOrWhiteSpace(request.ExistingContext)
            ? string.Empty
            : "\n- Do not assign a focus that repeats or paraphrases an existing question.";
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(materialSession.TeacherInstructions);
        var jsonExample = (request.IncludeTitle, materialSession.HasMaterials) switch
        {
            (true, true) => """{"title":"...","materialFiles":["file.txt"],"slots":[{"number":1,"focus":"one-line focus"}]}""",
            (true, false) => """{"title":"...","slots":[{"number":1,"focus":"one-line focus"}]}""",
            (false, true) => """{"materialFiles":["file.txt"],"slots":[{"number":1,"focus":"one-line focus"}]}""",
            _ => """{"slots":[{"number":1,"focus":"one-line focus"}]}"""
        };
        var materialFilesRule = materialSession.HasMaterials
            ? "\n- materialFiles lists the materials files you actually used; omit it or use [] when none were read."
            : string.Empty;
        return $$"""
            {{intro}}

            Return compact minified JSON:
            {{jsonExample}}

            {{QuestionFormPlanningRules}}
            {{GeneratedQuizWritingRules.DomainPedagogyRules}}

            Rules:
            {{titleRule}}
            {{languageRule}}
            - slots must contain exactly one item per requested question, numbered from 1.
            - each focus is one short line naming a concrete scenario, condition/direction, or bug that slot should test.
            - do not assign the same code pattern or mistake to two slots.{{dedupRule}}{{materialFilesRule}}{{teacherBlock}}
            """;
    }

    private static string BuildUserPrompt(QuizBlueprintPlannerRequest request, MaterialSession materialSession)
    {
        var builder = new StringBuilder();
        builder.AppendLine(QuizGenerationPromptRules.FormatDifficultyBlock(
            request.Difficulty,
            request.AssignPoints,
            followInstruction: "Assign a distinct focus to each planned slot."));
        var announcedTypes = request.IncludeTitle
            ? request.QuestionTypes
            : QuizQuestionPlan.TypesAnnouncedInUserPrompt(
                request.QuestionTypes,
                request.AlreadyPresentOnceTypes);
        builder.Append("Question types: ").Append(QuizGenerationService.QuestionTypesLabel(announcedTypes)).AppendLine();
        builder.Append("Number of questions: ").Append(request.QuestionCount).AppendLine();
        if (materialSession.HasMaterials)
        {
            builder.Append(MaterialPromptGuidance.FormatUserMaterialsBlock(
                "Read the matching files once, then write the blueprint.",
                materialSession.InlineFileList));
        }

        builder.AppendLine();
        builder.AppendLine("Question plan (assign a distinct focus to each slot):");
        builder.AppendLine(QuizQuestionPlan.BuildQuestionPlan(
            request.QuestionCount,
            request.QuestionTypes,
            request.AlreadyPresentOnceTypes,
            request.Difficulty,
            request.AssignPoints));
        if (!string.IsNullOrWhiteSpace(request.ExistingContext))
        {
            builder.AppendLine();
            builder.AppendLine(request.ExistingContext.Trim());
        }

        builder.AppendLine();
        builder.AppendLine("Topic and focus:");
        builder.Append(request.Topic);
        return builder.ToString();
    }
}
