using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal readonly record struct QuizGenerationUserPromptSpec(
    QuizGenerationDifficulty Difficulty,
    QuizGenerationQuestionTypes QuestionTypes,
    int QuestionCount,
    bool HasMaterials,
    bool AssignPoints,
    string? MaterialFilesSummary);

public sealed partial class QuizGenerationService : IQuizGenerationService
{
    public const int DefaultQuestionCount = 10;
    public const int DefaultAdditionalQuestionCount = 5;
    public const int MinQuestionCount = 1;
    public const int MaxQuestionCount = 30;
    public const int MinGeneratedChoiceCount = GeneratedQuizParser.MinGeneratedChoiceCount;

    internal const string FollowQuestionPlanRule =
        "- Follow the question plan in the user message in order; use each slot's form and type without reordering, dropping, or swapping. Use a definition only on Define or Matching; for Predict and Fill the gap, prefer an outcome the student must work out. The JSON samples show the schema and five forms, not every form.";

    internal const string FollowBlueprintPlanRule =
        "- Follow the Full quiz blueprint in the user message in order; use each assigned slot's form and type without reordering, dropping, or swapping. Use a definition only on Define or Matching; for Predict and Fill the gap, prefer an outcome the student must work out. The JSON samples show the schema and five forms, not every form.";

    internal const string ReturnRequestedCountRule =
        "- Return exactly the requested number of questions.";

    internal const string ReturnAssignedCountRule =
        "- Return exactly the assigned number of questions.";
    public const int MaxGeneratedOrderStepCount = GeneratedQuizParser.MaxGeneratedOrderStepCount;
    public const int MaxGeneratedMatchingPairCount = GeneratedQuizParser.MaxGeneratedMatchingPairCount;
    public const QuizGenerationDifficulty DefaultDifficulty = QuizGenerationDifficulty.OnLevel;
    public const QuizGenerationQuestionTypes DefaultQuestionTypes = QuizGenerationQuestionTypes.All;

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
            throw new QuizGenerationException("Опишите тест, который нужно создать.");
        }

        var questionTypes = request.QuestionTypes & QuizGenerationQuestionTypes.All;
        if (questionTypes == QuizGenerationQuestionTypes.None)
        {
            throw new QuizGenerationException("Выберите хотя бы один тип вопросов.");
        }

        var configured = LlmGenerationHelper.RequireConfigured(settings);
        var questionCount = ClampQuestionCount(request.QuestionCount);
        var materialSession = LlmGenerationHelper.CreateMaterialSession(
            request.Materials,
            toolProgress);
        var (title, slots, materialExcerpts) = await DraftQuizAsync(
            request,
            questionCount,
            configured,
            materialSession,
            toolProgress,
            cancellationToken);

        var audited = await GeneratedQuizAuditor.AuditDraftsAsync(
            slots,
            _chatClient,
            configured,
            new QuizAuditOptions(
                toolProgress,
                materialSession.TeacherInstructions,
                CalibratePoints: request.AssignPoints,
                Difficulty: request.Difficulty,
                Context: new QuizAuditContext(
                    Topic: prompt,
                    QuestionPlan: QuizQuestionPlan.BuildQuestionPlan(
                        questionCount,
                        questionTypes,
                        includeType: false),
                    MaterialExcerpts: materialExcerpts)),
            cancellationToken);
        var questions = CollectSurvivingQuestions(
            audited,
            slots,
            GeneratedQuizDraftParser.EmptyQuizDraftMessage);
        return new GeneratedQuiz(title, questions);
    }

    private async Task<(string Title, IReadOnlyList<QuizAuditDraftSlot> Slots, string? MaterialExcerpts)> DraftQuizAsync(
        QuizGenerationRequest request,
        int questionCount,
        LlmSettings configured,
        MaterialSession materialSession,
        IProgress<LlmToolActivity>? toolProgress,
        CancellationToken cancellationToken)
    {
        var prompt = request.Prompt?.Trim() ?? string.Empty;
        var questionTypes = request.QuestionTypes & QuizGenerationQuestionTypes.All;
        if (questionCount >= QuizShardPartitioner.DraftShardThreshold)
        {
            var parallel = await QuizParallelDraftOrchestrator.DraftAsync(
                _chatClient,
                configured,
                materialSession,
                new QuizParallelDraftRequest
                {
                    Topic = prompt,
                    QuestionCount = questionCount,
                    Difficulty = request.Difficulty,
                    QuestionTypes = questionTypes,
                    AssignPoints = request.AssignPoints,
                    IncludeTitle = true,
                    MatchingAtMostOnce = questionTypes != QuizGenerationQuestionTypes.Matching
                },
                toolProgress,
                cancellationToken);
            return (parallel.Title, parallel.Slots, parallel.MaterialExcerpts);
        }

        var systemPrompt = BuildSystemPrompt(
            materialSession.HasMaterials,
            materialSession.TeacherInstructions,
            request.AssignPoints,
            matchingAtMostOnce: questionTypes != QuizGenerationQuestionTypes.Matching);
        var userPrompt = BuildUserPrompt(
            prompt,
            request.Difficulty,
            questionTypes,
            questionCount,
            materialSession.HasMaterials,
            request.AssignPoints,
            materialSession.InlineFileList);
        var completionRequest = new LlmCompletionRequest(
            systemPrompt, userPrompt, configured, materialSession.Tools, toolProgress)
        {
            SessionLabel = "Draft"
        };
        var draft = await LlmGenerationHelper.CompleteWithRepairAsync(
            _chatClient,
            completionRequest,
            content => GeneratedQuizDraftParser.ParseQuizDraft(content, questionCount, request.AssignPoints),
            LlmRepairKind.Quiz,
            cancellationToken);
        return (draft.Title, draft.Slots, materialSession.CapturedMaterialExcerpts);
    }

    private static List<QuestionContent> CollectSurvivingQuestions(
        IReadOnlyList<QuestionContent?> audited,
        IReadOnlyList<QuizAuditDraftSlot> slots,
        string emptyFallback)
    {
        var questions = audited
            .Where(question => question is not null)
            .Select(question => question!)
            .OrderBy(question => question.Points)
            .ToList();
        if (questions.Count == 0)
        {
            throw NoSurvivingQuestions(slots, emptyFallback);
        }

        return questions;
    }

    private static QuizGenerationException NoSurvivingQuestions(
        IReadOnlyList<QuizAuditDraftSlot> slots,
        string emptyFallback)
    {
        if (slots.Count > 0 && slots.All(slot => slot.IsLongOpenTextFailure))
        {
            return new QuizGenerationException(AllOpenTextDroppedMessage());
        }

        var firstError = slots
            .Select(slot => slot.ValidationError)
            .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
        return new QuizGenerationException(firstError ?? emptyFallback);
    }

    private static string AllOpenTextDroppedMessage() =>
        $"Все открытые вопросы отброшены: верный ответ должен содержать не больше двух токенов, а вывод программы — не больше {GeneratedOpenTextParser.MaxGeneratedProgramOutputLines} строк и {GeneratedOpenTextParser.MaxGeneratedProgramOutputChars} символов. Сократите ответ или сделайте вопрос с вариантами.";

    public static int ClampQuestionCount(int questionCount)
    {
        if (questionCount <= 0)
        {
            return DefaultQuestionCount;
        }

        return Math.Clamp(questionCount, MinQuestionCount, MaxQuestionCount);
    }

    internal static string BuildUserPrompt(
        string prompt,
        QuizGenerationDifficulty difficulty,
        QuizGenerationQuestionTypes questionTypes,
        int questionCount,
        bool hasMaterials = false,
        bool assignPoints = true, string? materialFilesSummary = null) =>
        ComposeUserPrompt(
            new QuizGenerationUserPromptSpec(
                difficulty,
                questionTypes,
                questionCount,
                hasMaterials,
                assignPoints,
                materialFilesSummary),
            QuizQuestionPlan.BuildQuestionPlan(
                questionCount,
                questionTypes,
                difficulty: difficulty,
                assignPoints: assignPoints),
            $"""
            Topic and focus:
            {prompt}
            """);

    internal static string ComposeUserPrompt(
        QuizGenerationUserPromptSpec spec,
        string questionPlan,
        string trailingSections)
    {
        var profile = Profile(spec.Difficulty);
        var pointsTarget = spec.AssignPoints
            ? $"\n- {profile.PointsTarget}"
            : string.Empty;
        var materials = spec.HasMaterials
            ? MaterialPromptGuidance.FormatUserMaterialsBlock("Read the matching lines once, then write the questions. Names, terms, and notation in the questions come from those lines.", spec.MaterialFilesSummary)
            : string.Empty;

        return $"""
            {FormatRulesHeader(spec, profile, pointsTarget, materials, $"Number of questions: {spec.QuestionCount} (return exactly {spec.QuestionCount} questions).")}
            Question plan (write the questions in this order; each item uses a different part of the topic):
            {questionPlan}
            {trailingSections}
            """;
    }

    internal static string FormatShardDraftHeader(QuizGenerationUserPromptSpec spec)
    {
        var profile = Profile(spec.Difficulty);
        var pointsTarget = spec.AssignPoints
            ? $"\n- {profile.PointsTarget}"
            : string.Empty;
        return FormatRulesHeader(
            spec,
            profile,
            pointsTarget,
            materials: string.Empty,
            $"Total quiz size: {spec.QuestionCount} questions (write only your assigned subset below).")
            .Replace("Follow the question plan.", "Follow the Full quiz blueprint.", StringComparison.Ordinal);
    }

    private static string FormatRulesHeader(
        QuizGenerationUserPromptSpec spec,
        DifficultyProfile profile,
        string pointsTarget,
        string materials,
        string countLine) =>
        $"""
            Difficulty: {DifficultyLabel(spec.Difficulty)}
            - {profile.Instruction}
            - {profile.SizeRule}
            - {profile.EdgeRule}{pointsTarget}
            Question types: {QuestionTypesLabel(spec.QuestionTypes)}
            - {QuestionTypesInstruction(spec.QuestionTypes)}
            {countLine}
            {materials}
            """;

    internal static string BuildSystemPrompt(
        bool hasMaterials = false,
        string? teacherInstructions = null,
        bool assignPoints = true,
        bool includeTitle = true,
        string? extraAudienceRule = null,
        bool matchingAtMostOnce = true,
        bool additionalQuestions = false)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules("stop calling tools and write the quiz from the topic directly");
        var intro = SystemIntro(hasMaterials, additionalQuestions, searchRules);
        var extraAudience = string.IsNullOrWhiteSpace(extraAudienceRule)
            ? string.Empty
            : extraAudienceRule.Trim() + "\n";
        var languageRule = additionalQuestions
            ? "- Write prompts, choice text, and matching meanings in the same language as the existing quiz. If the teacher's additional focus explicitly asks for another language, use that language instead."
            : "- Write title, prompts, choice text, and matching meanings in the same language as the teacher's topic text under \"Topic and focus\". If that topic explicitly asks for another language, use that language instead.";
        var titleRule = includeTitle
            ? "- title and every prompt must be non-empty."
            : "- Every prompt must be non-empty.";

        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        var jsonShape = GeneratedQuizWritingRules.JsonShapeExample(assignPoints, includeTitle);
        var matchingWithCap = matchingAtMostOnce
            ? GeneratedQuizWritingRules.MatchingStyleWithAtMostOnce
            : GeneratedQuizWritingRules.MatchingStyle;
        var pointsAudience = assignPoints
            ? GeneratedQuestionPointsRubric.GeneratorPointsAudience
            : "- Do not include a points field on questions. Every question uses the same default weight.";
        var pointsRule = assignPoints
            ? GeneratedQuestionPointsRubric.GeneratorPointsRule
            : "- Do not include a points field on questions.";

        return $$"""
            {{intro}}

            Use only the allowed question types listed in the user message. Include an answer key. Do not invent other question types.

            JSON shape:
            {{jsonShape}}

            Audience:
            - Difficulty is how hard each item is. The question plan names the job. Do not change a slot's form to match difficulty.
            {{pointsAudience}}
            - Cover distinct parts of the topic. Do not write near-duplicate questions. One question, choice, or matching pair must not state the answer to another question.
            {{extraAudience}}- Choice questions: prefer four options (at least three), all distinct.
            {{GeneratedQuizWritingRules.SharedStyle}}
            {{GeneratedQuizWritingRules.DomainPedagogyRules}}
            {{languageRule}}

            Question form:
            - Each question stands alone: include any needed program, table, figure text, dialogue, or claims inside the prompt. Never refer to a textbook, figure number, lesson, chapter, topic, materials, or class — state the setup or question directly. Bad: «В теме «Цикл `for`» рассматривалась общая форма этого цикла. Сопоставь элементы этой формы с их значением.» Good: «Сопоставь каждую часть заголовка цикла `for` с её назначением.»
            {{FollowQuestionPlanRule}}
            - Never put the expected answer in the prompt prose, neither as a digit nor as a word (Five = 5, пять = 5). Code/calculation may contain that value once as an input, never as a prose wish or goal (Bad: "done five times" above `range(5)` with answer 5; Good: "done on each pass"). A target result may appear once when choosing which snippet produces it (the target, not the answer).
            - Predict: value the student must work out (printed output, variable value, calculation, or passage consequence). Use `numeric` for one number or `program-output` for <= 5 short lines; if a program prints more, ask for one specific value (last line, final variable, line count) or use choices.
            {{GeneratedQuizWritingRules.OrderStyle}}
            - Diagnose: one mistake in short code, calculation, or steps; the shown lines must actually produce that failure, and the correct choice must fix it without already being present in the shown lines.
            - Next step: state the goal and correct steps already done (no mistake in them); ask for the one next action, not the rest of the sequence (open-text only if one token).
            - Apply: a fresh situation with new names/numbers; the answer is the fitting rule, tool, or method (not a computed value). State the scenario in plain prose — do not prefix with a meta-label like "New situation:" or «Новая обстановка:».
            - Choose the one that works: pick which snippet(s)/expression(s)/action(s) produce a stated result (for multiple-choice, include two or more working options when the topic allows). When options share the same program except one token/condition, put the program with a gap in the prompt and only the differing part in the choices (`a[i] > max` vs `a[i] < max`).
            - Fill the gap: one missing token (number, word, operator, flag, or menu name) that makes the shown result true.
            - What changed: two short versions differing by one detail; the answer must require both versions (never show two listings and ask only what the second prints — that is Predict with a decoy; never cite the first output without showing the first program). Ask how the second result differs from the first (e.g., "How does the output of the second differ from the first?"), or show one listing, name the one change in the stem, and ask for the new result (open-text in 1–2 tokens). If only one program is needed, use Predict instead.
            - Disagree: two claims or finished attempts at the same goal (at most once). Include both sides and the code/steps they discuss so "Who is right?" is decidable from the prompt alone.
            {{matchingWithCap}}
            - Define: name one term and ask its meaning (at most once; no lesson/textbook reference). Choices are short nearby meanings from the same topic, exactly one accurate. Bad: one-token blank ("A layer is a ___"). Good: "What is a selection?" with four short meanings.
            - Grounding & determinism: you may invent scenarios, but keep exact spelling for terms, notation, commands, and menu items from the topic or materials (no foreign synonyms). No tricks or undefined behavior.

            Rules:
            {{titleRule}}
            {{ReturnRequestedCountRule}}
            {{pointsRule}}
            {{GeneratedQuizWritingRules.TypeConstraints}}{{teacherBlock}}
            """;
    }

    private static string SystemIntro(bool hasMaterials, bool additionalQuestions, string searchRules)
    {
        if (!additionalQuestions)
        {
            return hasMaterials
                ? $"""
                You generate school quizzes from a teacher-supplied materials folder (a textbook chapter, notes, a worksheet).

                {MaterialPromptGuidance.ToolCatalogBlock}

                {searchRules}
                When that text is enough for the requested number of questions, reply with the quiz json only. Do not wrap it in markdown. You may invent a short situation that stays inside what the materials teach. Names, terms, notation, commands, and wording come from the materials. Do not replace them with a synonym from another book or another tool. The correct outcome must follow from the materials and must not contradict them.
                """
                : """
                You generate school quizzes. Reply with a json object only.
                """;
        }

        return hasMaterials
            ? $"""
            You generate additional school quiz questions to append to an existing quiz from a teacher-supplied materials folder (a textbook chapter, notes, a worksheet).

            {MaterialPromptGuidance.ToolCatalogBlock}

            {searchRules}
            When that text is enough for the requested number of questions, reply with the questions json only. Do not wrap it in markdown. You may invent a short situation that stays inside what the materials teach. Names, terms, notation, commands, and wording come from the materials. Do not replace them with a synonym from another book or another tool. The correct outcome must follow from the materials and must not contradict them.
            """
            : """
            You generate additional school quiz questions to append to an existing quiz. Reply with a json object only.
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

    internal static string QuestionTypesLabel(QuizGenerationQuestionTypes questionTypes)
    {
        return string.Join(", ", TypeJsonNames(questionTypes));
    }

    private static DifficultyProfile Profile(QuizGenerationDifficulty difficulty)
    {
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy => new DifficultyProfile(
                Instruction:
                "Easy — one rule or one fact per item, at most a 1–2 step trace. Wrong choices are common beginner slips. Order questions use 3 steps and matching questions 3–4 pairs. Follow the question plan. Easy is the demand, not the job.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to at most 3 lines, with no nesting.",
                EdgeRule:
                "Do not use edge cases (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Target tiers: 1 (recall) and 2 (apply) only; keep every question within 1–2 points."),
            QuizGenerationDifficulty.Challenge => new DifficultyProfile(
                Instruction:
                "Challenge — stretch items that are still solvable in class, not university-level: trace 3 or more steps, or a loop or condition that changes state. Wrong choices are subtle misconceptions, such as off-by-one errors or `<` vs `<=`. What changed hinges on a one-character change. Order questions use 4–5 steps (never repeat or pad steps just to reach 5) and matching questions 5–6 pairs (never pad with extra terms or tautologies just to reach 5–6). Follow the question plan. Challenge is the demand, not the job.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to at most 8 lines. One nested loop or condition is allowed.",
                EdgeRule:
                "Up to about a third of the questions may use a fair edge the lesson covers (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Target tiers: 2 (apply), 3 (multi-step), and 4 (complex) for multi-branch or nested work; keep recall slots (Matching or Define) at 1."),
            _ => new DifficultyProfile(
                Instruction:
                "On-level — classroom-typical demand, not easier and not a stretch. Follow the question plan. A lesson check is a spread of jobs, not copies of working out a result: one short recall (Matching or Define), several applications of the taught skill, one mistake to find (Diagnose), and one transfer to a new situation (Apply). Difficulty does not change those jobs.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to a few simple lines.",
                EdgeRule:
                "At most one question may use a fair edge the lesson covers (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Target tiers: 1 (recall), 2 (apply), and 3 (multi-step); do not use 4 on On-level.")
        };
    }

    private readonly record struct DifficultyProfile(
        string Instruction,
        string SizeRule,
        string EdgeRule,
        string PointsTarget);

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
        var names = new List<string>(5);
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

        if (questionTypes.HasFlag(QuizGenerationQuestionTypes.Order))
        {
            names.Add("order");
        }

        if (questionTypes.HasFlag(QuizGenerationQuestionTypes.Matching))
        {
            names.Add("matching");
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
}
