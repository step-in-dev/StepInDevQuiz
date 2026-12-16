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

public sealed class QuizGenerationService : IQuizGenerationService
{
    public const int DefaultQuestionCount = 10;
    public const int DefaultAdditionalQuestionCount = 5;
    public const int MinQuestionCount = 1;
    public const int MaxQuestionCount = 30;
    public const int MinGeneratedChoiceCount = GeneratedQuizParser.MinGeneratedChoiceCount;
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
        var systemPrompt = BuildSystemPrompt(
            materialSession.HasMaterials,
            materialSession.TeacherInstructions,
            request.AssignPoints);
        var userPrompt = BuildUserPrompt(
            prompt,
            request.Difficulty,
            questionTypes,
            questionCount,
            materialSession.HasMaterials,
            request.AssignPoints,
            materialSession.InlineFileList);
        var completionRequest = new LlmCompletionRequest(
            systemPrompt, userPrompt, configured, materialSession.Tools, toolProgress);
        var draft = await LlmGenerationHelper.CompleteWithRepairAsync(
            _chatClient,
            completionRequest,
            content => GeneratedQuizDraftParser.ParseQuizDraft(content, questionCount, request.AssignPoints),
            LlmRepairKind.Quiz,
            cancellationToken);

        var audited = await GeneratedQuizAuditor.AuditDraftsAsync(
            draft.Slots,
            _chatClient,
            configured,
            new QuizAuditOptions(toolProgress, materialSession.TeacherInstructions),
            cancellationToken);
        var questions = CollectSurvivingQuestions(audited, draft.Slots);
        return new GeneratedQuiz(draft.Title, questions);
    }

    public async Task<GeneratedQuestionsResult> GenerateAdditionalQuestions(
        QuizQuestionAdditionRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.ExistingQuiz);
        ArgumentNullException.ThrowIfNull(settings);

        var remainingCapacity = QuizLimits.MaxQuestionsPerQuiz - request.ExistingQuiz.Questions.Count;
        if (remainingCapacity <= 0)
        {
            throw new QuizGenerationException(
                $"В тесте уже максимум вопросов ({QuizLimits.MaxQuestionsPerQuiz}).");
        }

        var questionTypes = request.QuestionTypes & QuizGenerationQuestionTypes.All;
        if (questionTypes == QuizGenerationQuestionTypes.None)
        {
            throw new QuizGenerationException("Выберите хотя бы один тип вопросов.");
        }

        var usableExisting = QuizQuestionAdditionPrompt.GetUsableQuestions(request.ExistingQuiz);
        var prompt = request.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0 && usableExisting.Count == 0)
        {
            throw new QuizGenerationException("Опишите, какие вопросы нужно добавить.");
        }

        var configured = LlmGenerationHelper.RequireConfigured(settings);
        var questionCount = ClampAdditionalQuestionCount(request.QuestionCount, remainingCapacity);
        var materialSession = LlmGenerationHelper.CreateMaterialSession(request.Materials, toolProgress);
        var alreadyPresentOnceTypes = usableExisting.Any(question => question.Type == QuestionType.Matching)
            ? QuizGenerationQuestionTypes.Matching
            : QuizGenerationQuestionTypes.None;
        var additionRequest = request with { Prompt = prompt, QuestionTypes = questionTypes };
        var systemPrompt = QuizQuestionAdditionPrompt.BuildSystemPrompt(
            materialSession.HasMaterials,
            materialSession.TeacherInstructions,
            request.AssignPoints);
        var userPrompt = QuizQuestionAdditionPrompt.BuildUserPrompt(
            additionRequest,
            usableExisting,
            questionCount,
            materialSession,
            alreadyPresentOnceTypes);
        var completionRequest = new LlmCompletionRequest(
            systemPrompt, userPrompt, configured, materialSession.Tools, toolProgress);
        var draft = await LlmGenerationHelper.CompleteWithRepairAsync(
            _chatClient,
            completionRequest,
            content => GeneratedQuizDraftParser.ParseAdditionalQuestionsDraft(
                content,
                questionCount,
                request.AssignPoints),
            LlmRepairKind.AdditionalQuestions,
            cancellationToken);

        var audited = await GeneratedQuizAuditor.AuditDraftsAsync(
            draft.Slots,
            _chatClient,
            configured,
            new QuizAuditOptions(toolProgress, materialSession.TeacherInstructions),
            cancellationToken);
        var questions = CollectSurvivingQuestions(audited, draft.Slots);
        return new GeneratedQuestionsResult(questions, questionCount);
    }

    private static List<QuestionContent> CollectSurvivingQuestions(
        IReadOnlyList<QuestionContent?> audited,
        IReadOnlyList<QuizAuditDraftSlot> slots)
    {
        var questions = audited
            .Where(question => question is not null)
            .Select(question => question!)
            .OrderBy(question => question.Points)
            .ToList();
        if (questions.Count == 0)
        {
            throw NoSurvivingQuestions(slots);
        }

        return questions;
    }

    private static QuizGenerationException NoSurvivingQuestions(IReadOnlyList<QuizAuditDraftSlot> slots)
    {
        if (slots.Count > 0 && slots.All(slot => slot.IsLongOpenTextFailure))
        {
            return new QuizGenerationException(AllOpenTextDroppedMessage());
        }

        var firstError = slots
            .Select(slot => slot.ValidationError)
            .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
        return new QuizGenerationException(
            firstError ?? "В сгенерированном тесте должен быть хотя бы один вопрос.");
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

    public static int ClampAdditionalQuestionCount(int questionCount, int maxAllowed)
    {
        var cap = Math.Clamp(maxAllowed, 0, MaxQuestionCount);
        if (cap == 0)
        {
            return 0;
        }

        if (questionCount <= 0)
        {
            return Math.Min(DefaultAdditionalQuestionCount, cap);
        }

        return Math.Clamp(questionCount, MinQuestionCount, cap);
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
            BuildQuestionPlan(questionCount, questionTypes),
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
            Difficulty: {DifficultyLabel(spec.Difficulty)}
            - {profile.Instruction}
            - {profile.SizeRule}
            - {profile.EdgeRule}{pointsTarget}
            Question types: {QuestionTypesLabel(spec.QuestionTypes)}
            - {QuestionTypesInstruction(spec.QuestionTypes)}
            Number of questions: {spec.QuestionCount} (return exactly {spec.QuestionCount} questions).
            {materials}
            Question plan (write the questions in this order; each item uses a different part of the topic):
            {questionPlan}
            {trailingSections}
            """;
    }

    internal static string BuildQuestionPlan(int questionCount, QuizGenerationQuestionTypes questionTypes) =>
        QuizQuestionPlan.BuildQuestionPlan(questionCount, questionTypes);

    internal static string BuildSystemPrompt(
        bool hasMaterials = false,
        string? teacherInstructions = null,
        bool assignPoints = true,
        bool includeTitle = true,
        string? extraAudienceRule = null)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules("stop calling tools and write the quiz from the topic directly");
        var intro = SystemIntro(hasMaterials, includeTitle, searchRules);
        var extraAudience = string.IsNullOrWhiteSpace(extraAudienceRule)
            ? string.Empty
            : extraAudienceRule.Trim() + "\n";
        var languageRule = includeTitle
            ? "- Write title, prompts, choice text, and matching meanings in the same language as the teacher's topic text under \"Topic and focus\". If that topic explicitly asks for another language, use that language instead."
            : "- Write prompts, choice text, and matching meanings in the same language as the existing quiz. If the teacher's additional focus explicitly asks for another language, use that language instead.";
        var titleRule = includeTitle
            ? "- title and every prompt must be non-empty."
            : "- Every prompt must be non-empty.";

        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        var jsonShape = GeneratedQuizWritingRules.JsonShapeExample(assignPoints, includeTitle);
        var matchingWithCap = GeneratedQuizWritingRules.MatchingStyleWithAtMostOnce;
        var pointsAudience = assignPoints
            ? $"""
              - points: integer from 1 to 5 for each question, based on how many steps the student must perform to answer — not on the question plan slot name:
                - 1: recall or recognize one fact, term, definition, or syntax rule — even when framed as a story, a code snippet, or two students arguing about that rule — or match terms to meanings.
                - 2: one-step calculation, 1–2 step trace, applying one rule to pick a command or next action, or ordering a short sequence.
                - 3: trace 3 or more operations in sequence, find the step where a sequence fails, or check every option independently against a rule or target result (such as multiple-choice where each option must be verified).
                - 4–5: trace multiple multi-step programs or branches to compare their outcomes, or trace a loop or condition with an edge case.
                A code listing or a two-student dialogue does not raise points if the student can answer from one rule without tracing the lines. When a question fits two bands, use the lower point value. Vary points across the quiz to match the work each question takes; do not give every question the same weight.
              """
            : "- Do not include a points field on questions. Every question uses the same default weight.";
        var pointsRule = assignPoints
            ? "- points: required integer from 1 to 5 on every question, after choices, acceptedAnswer, or openTextRule."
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
            {{extraAudience}}- Choice questions: prefer four options; include at least three. Distractors are plausible mistakes, not jokes and not "all of the above" or "none of the above". Do not repeat choice text on the same question. Wrong choices are different mistakes, not rewordings of the same mistake.
            {{GeneratedQuizWritingRules.SharedStyle}}
            {{GeneratedQuizWritingRules.DomainPedagogyRules}}
            {{languageRule}}

            Question form:
            - Each question stands alone. The student has only that prompt and its choices, not the textbook, the materials, or another question. When the answer depends on a program, a table, a figure, a dialogue, or two opinions, write them in the prompt. Do not mention the textbook, a figure number, "the program", or "the second student" unless that text is in the same prompt.
            - Do not refer to where the knowledge came from. Do not say that something was covered, shown, discussed, or studied in a topic, a lesson, a chapter, a paragraph, the textbook, the materials, or class, and do not open with a recap of the lesson. State the setup or the question directly. Bad: «В теме «Цикл `for`» рассматривалась общая форма этого цикла. Сопоставь элементы этой формы с их значением.» Good: «Сопоставь каждую часть заголовка цикла `for` с её назначением.» Bad: «Как было показано на уроке, …». Good: start with the situation or the question itself.
            - Bad: "Two students argue about the function in the Turtle program. Who is right?" The program and both claims are missing, so the question points at a textbook page. Good: quote the short program and both claims, then ask which claim matches what that program does.
            - For Predict and Fill the gap, prefer an outcome the student must work out. For What changed, the outcome is the effect of the one change, not the second result on its own. Use a definition only on the Define slot or a Matching pair. Order, Next step, Apply, Disagree, Matching, and Define keep the jobs defined below.
            - The JSON samples show the schema and five different forms. They are not the only forms.
            - Predict: the value the student must work out (what is printed, what a named variable holds, the result of a calculation, or what follows from a short passage). The answer is that value only. A numeric answer uses openTextRule mode "numeric". A short output of a few lines may be the answer with openTextRule mode "program-output". If the program prints more than a few short lines, do not ask the student to type the whole output. Ask for one value (the last printed line, the final value of a named variable, or how many lines), or use a choice question whose options are the layouts.
            - The value the student must give does not appear in the prompt's own sentences, neither as a digit nor as a word. Five and 5 are the same value, and so are пять and 5. A program or a calculation may contain that value once, as an input, inside a code fence or inline code. The sentences around it do not use it as a wish, a goal, or an expected result. Bad: "The student wants the action done five times" above a loop `for i in range(5)`, with accepted answer 5. Good: "The student wants the action done on each pass" above that same loop; the sentence has neither five nor 5. A stated result may appear once when the student must choose which option produces it, because that result is the target, not the answer.
            {{GeneratedQuizWritingRules.OrderStyle}}
            - Diagnose: one mistake in a few lines, a calculation, a reading, or a tool sequence. The answer is the line, the wrong step, the wrong menu, or what they see because of that mistake. The shown code, calculation, or steps produce that failure. The correct choice is a change those lines do not already have. Bad: the prompt says those steps failed, but they already match the correct choice. Good: the shown steps contain the mistake, and the correct choice is the change that removes it.
            - Next step: the prompt states the goal and the correct steps already done. Those steps contain no mistake. The answer is the one next action, not the rest of the sequence. Open-text only when that action is one token (a command, a menu name, or an operator). Bad: the shown steps already contain a mistake, or the student is asked for the whole remaining sequence. Good: the done steps are right, and the correct choice is the next command or menu.
            - Apply: a new situation, with new names or numbers, not the worked example copied. The answer is the rule, tool, or method that fits, not the value produced by applying it. Open-text is that name, one or two tokens. Describe the scenario directly in the prompt; do not prefix it with a meta-label such as "New situation:" or «Новая обстановка:». Bad: the prompt asks for the computed result of the new numbers, or opens with a label that only marks the form. Good: a fresh situation stated as ordinary prose, and the answer is the named method, tool, or rule from the lesson.
            - Choose the one that works: a few snippets, expressions, or actions; which ones produce a stated result. If the options would be the same program except for one token or one condition, put that program in the prompt with the gap marked and make the options the differing part, as in `a[i] > max` and `a[i] < max`.
            - Fill the gap: one missing token (number, word, operator, flag, or menu name) that makes the shown result true.
            - What changed: two short versions differ by one detail. The answer must need both versions: a student who reads only one of them cannot answer. Ask how the second result differs from the first, or show one version and name the one change in the stem, then ask for the new result. Write both short versions in the prompt when you show two listings. Do not show two full listings and ask only what the second one prints; the first listing then plays no part, and the item is a Predict question with a decoy. Do not cite the first version's output unless that first program is also in the prompt. Open-text: show one listing, name the one change in the stem, and ask for the new result in one or two tokens. Bad: "Two versions differ by one function. The first prints `7`. What does the second print?" above a single listing — the first version is missing. Bad: two listings that differ only in `range(1, 4)` vs `range(1, 5)`, then "What does the second print?" — the first listing plays no part. Good: the same two listings, then "How does the output of the second differ from the first?" with choices such as "one more number at the end", "one number fewer", "the same output", "starts one number later". Good: one listing with `range(1, 4)`, then "If `4` is replaced with `5`, what is the last printed number?". If the item needs only one program, use the Predict slot instead.
            - Disagree: two claims, or two finished attempts at the same goal; which claim matches the text, the program, or the tool, or which attempt fails and which step makes it fail. Use this form at most once. Write both sides in the prompt, plus the few lines or tool steps they are about. "Who is right?" must be decidable from that prompt.
            {{matchingWithCap}}
            - Define: the stem names one term and asks what it means ("What is a selection?", "A layer is a..."). It does not mention a lesson, a chapter, the textbook, or the materials. Each choice is a short meaning. Exactly one matches how the materials use that term. Wrong choices are nearby meanings from the same topic. Use this form at most once. Bad: a one-token blank ("A layer is a ___"), or a new situation that asks which rule or tool fits. Good: "What is a selection?" with four short meanings.
            - Follow the question plan in the user message. The JSON questions stay in that order. Use the form and type named on each item. Do not reorder, drop, or swap them.
            - You may invent the situation and the order of steps. When the topic or the materials already name a term, a person, a notation, a command, or a menu item, use that name with the same spelling. A synonym from another book or another tool is a different fact. The correct result must follow from the topic or the materials. Do not invent facts the materials contradict.
            - No tricks and no undefined behavior. The result must be determined.

            Rules:
            {{titleRule}}
            - Return exactly the requested number of questions.
            {{pointsRule}}
            {{GeneratedQuizWritingRules.TypeConstraints}}{{teacherBlock}}
            """;
    }

    private static string SystemIntro(bool hasMaterials, bool includeTitle, string searchRules)
    {
        if (includeTitle)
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
                "Most questions are 1 or 2 points."),
            QuizGenerationDifficulty.Challenge => new DifficultyProfile(
                Instruction:
                "Challenge — stretch items that are still solvable in class, not university-level: trace 3 or more steps, or a loop or condition that changes state. Wrong choices are subtle misconceptions, such as off-by-one errors or `<` vs `<=`. What changed hinges on a one-character change. Order questions use 4–5 steps (never repeat or pad steps just to reach 5) and matching questions 5–6 pairs. Follow the question plan. Challenge is the demand, not the job.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to at most 8 lines. One nested loop or condition is allowed.",
                EdgeRule:
                "Up to about a third of the questions may use a fair edge the lesson covers (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Most questions are 3 or 4 points; use 5 for multi-branch tracing."),
            _ => new DifficultyProfile(
                Instruction:
                "On-level — classroom-typical demand, not easier and not a stretch. Follow the question plan. A lesson check is a spread of jobs, not copies of working out a result: one short recall (Matching or Define), several applications of the taught skill, one mistake to find (Diagnose), and one transfer to a new situation (Apply). Difficulty does not change those jobs.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to a few simple lines.",
                EdgeRule:
                "At most one question may use a fair edge the lesson covers (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Most classroom questions are 1 to 3 points; use 4 or 5 only when the question genuinely requires multi-step tracing across cases.")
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
