using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizGenerationService : IQuizGenerationService
{
    public const int DefaultQuestionCount = 10;
    public const int MinQuestionCount = 1;
    public const int MaxQuestionCount = 30;
    public const int MinGeneratedChoiceCount = QuizLimits.MinMatchingPairs;
    public const int MaxGeneratedOrderStepCount = 5;
    public const int MaxGeneratedMatchingPairCount = QuizLimits.MaxMatchingPairs;
    public const QuizGenerationDifficulty DefaultDifficulty = QuizGenerationDifficulty.OnLevel;
    public const QuizGenerationQuestionTypes DefaultQuestionTypes = QuizGenerationQuestionTypes.All;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private static readonly QuestionFormSpec[] QuestionForms =
    [
        new("Predict", [QuizGenerationQuestionTypes.OpenText, QuizGenerationQuestionTypes.SingleChoice], Once: false),
        new("Order", [QuizGenerationQuestionTypes.Order], Once: false),
        new("Diagnose", [QuizGenerationQuestionTypes.SingleChoice, QuizGenerationQuestionTypes.OpenText], Once: false),
        new("Next step", [QuizGenerationQuestionTypes.SingleChoice, QuizGenerationQuestionTypes.OpenText], Once: false),
        new("Apply", [QuizGenerationQuestionTypes.SingleChoice, QuizGenerationQuestionTypes.OpenText], Once: false),
        new("Disagree", [QuizGenerationQuestionTypes.SingleChoice], Once: true),
        new("Matching", [QuizGenerationQuestionTypes.Matching], Once: true),
        new("Choose the one that works", [QuizGenerationQuestionTypes.MultipleChoice, QuizGenerationQuestionTypes.SingleChoice], Once: false),
        new("Define", [QuizGenerationQuestionTypes.SingleChoice], Once: true, OmitWhen: QuizGenerationQuestionTypes.Matching),
        new("Fill the gap", [QuizGenerationQuestionTypes.OpenText, QuizGenerationQuestionTypes.SingleChoice], Once: false),
        new("What changed", [QuizGenerationQuestionTypes.SingleChoice, QuizGenerationQuestionTypes.OpenText], Once: false)
    ];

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

        var configured = settings.Normalized();
        if (!configured.IsConfigured)
        {
            throw new QuizGenerationException("Укажите адрес провайдера, ключ API и модель в настройках.");
        }

        var questionCount = ClampQuestionCount(request.QuestionCount);
        var tools = CreateMaterialTools(request.MaterialsFolderPath);
        string? teacherInstructions = null;
        if (tools is MaterialFolderTools materialTools)
        {
            teacherInstructions = materialTools.ReadRootAgentsFile();
        }

        if (tools is not null && toolProgress is not null)
        {
            tools = new ReportingLlmToolSession(tools, toolProgress);
        }

        var hasMaterials = tools is not null;
        var systemPrompt = BuildSystemPrompt(
            request.Difficulty,
            questionTypes,
            questionCount,
            hasMaterials,
            teacherInstructions,
            request.AssignPoints);
        var userPrompt = BuildUserPrompt(
            prompt,
            request.Difficulty,
            questionTypes,
            questionCount,
            hasMaterials);
        var content = await _chatClient.CompleteJsonAsync(
            systemPrompt,
            userPrompt,
            configured,
            tools,
            cancellationToken);

        try
        {
            return ParseOrThrowEmpty(content, questionCount, request.AssignPoints);
        }
        catch (QuizGenerationException ex)
        {
            toolProgress?.Report(LlmToolActivity.Status("Просим модель исправить ответ…"));
            var repaired = await _chatClient.CompleteJsonAsync(
                systemPrompt,
                BuildRepairUserPrompt(userPrompt, content, ex.Message),
                configured,
                tools: null,
                cancellationToken);
            return ParseOrThrowEmpty(repaired, questionCount, request.AssignPoints);
        }
    }

    private static GeneratedQuiz ParseOrThrowEmpty(string? content, int questionCount, bool assignPoints)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        return Parse(content, questionCount, assignPoints);
    }

    public static int ClampQuestionCount(int questionCount)
    {
        if (questionCount <= 0)
        {
            return DefaultQuestionCount;
        }

        return Math.Clamp(questionCount, MinQuestionCount, MaxQuestionCount);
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

    internal static GeneratedQuiz Parse(string content, int questionCount, bool assignPoints = true)
    {
        var json = StripMarkdownFence(content);
        GeneratedQuizDocument document;
        try
        {
            document = JsonSerializer.Deserialize<GeneratedQuizDocument>(json, JsonOptions)
                ?? throw new QuizGenerationException("Модель не вернула объект теста.");
        }
        catch (JsonException ex)
        {
            throw new QuizGenerationException("Модель вернула некорректный JSON.", ex);
        }

        return ToGeneratedQuiz(document, ClampQuestionCount(questionCount), assignPoints);
    }

    internal static string StripMarkdownFence(string content)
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

    internal static string BuildUserPrompt(
        string prompt,
        QuizGenerationDifficulty difficulty,
        QuizGenerationQuestionTypes questionTypes,
        int questionCount,
        bool hasMaterials = false)
    {
        var materials = hasMaterials
            ? """

              Materials folder: available via list_files, grep, and read_file. Read the matching lines once, then write the questions. Names, terms, and notation in the questions come from those lines.
              """
            : string.Empty;

        return $"""
            Difficulty: {DifficultyLabel(difficulty)}
            Question types: {QuestionTypesLabel(questionTypes)}
            Number of questions: {questionCount}
            {materials}
            Question plan (write the questions in this order; each item uses a different part of the topic):
            {BuildQuestionPlan(questionCount, questionTypes)}
            Topic and focus:
            {prompt}
            """;
    }

    internal static string BuildRepairUserPrompt(
        string originalUserPrompt,
        string? previousContent,
        string errorMessage)
    {
        var previous = string.IsNullOrWhiteSpace(previousContent)
            ? "(empty)"
            : previousContent.Trim();
        var error = string.IsNullOrWhiteSpace(errorMessage)
            ? "The previous quiz JSON was invalid."
            : errorMessage.Trim();

        return $"""
            The previous quiz JSON failed validation.
            Error: {error}
            Return a corrected quiz as a json object only. Do not call tools. Keep the same topic, question plan, and language. Fix only what the error requires.

            Original request:
            {originalUserPrompt.Trim()}

            Previous response:
            {previous}
            """;
    }

    internal static string BuildQuestionPlan(int questionCount, QuizGenerationQuestionTypes questionTypes)
    {
        var slots = AssignQuestionPlan(questionCount, questionTypes);
        var lines = new string[slots.Count];
        for (var index = 0; index < slots.Count; index++)
        {
            lines[index] = $"{index + 1}. {slots[index].Form}, {slots[index].Type}";
        }

        return string.Join('\n', lines);
    }

    private static List<QuestionPlanSlot> AssignQuestionPlan(
        int questionCount,
        QuizGenerationQuestionTypes questionTypes)
    {
        var usable = new List<QuestionPlanSlot>(QuestionForms.Length);
        var repeatable = new List<QuestionPlanSlot>(QuestionForms.Length);
        foreach (var form in QuestionForms)
        {
            if (form.OmitWhen != QuizGenerationQuestionTypes.None
                && questionTypes.HasFlag(form.OmitWhen))
            {
                continue;
            }

            var type = ResolveFormType(form.PreferredTypes, questionTypes);
            if (type is null)
            {
                continue;
            }

            var slot = new QuestionPlanSlot(form.Name, type);
            usable.Add(slot);
            if (!form.Once)
            {
                repeatable.Add(slot);
            }
        }

        if (repeatable.Count == 0)
        {
            repeatable.AddRange(usable);
        }

        var slots = new List<QuestionPlanSlot>(questionCount);
        foreach (var slot in usable)
        {
            if (slots.Count == questionCount)
            {
                break;
            }

            slots.Add(slot);
        }

        var repeatIndex = 0;
        while (slots.Count < questionCount)
        {
            var candidateIndex = repeatIndex % repeatable.Count;
            var candidate = repeatable[candidateIndex];
            if (slots.Count > 0
                && candidate.Form == slots[^1].Form
                && repeatable.Count > 1)
            {
                candidateIndex = (candidateIndex + 1) % repeatable.Count;
                candidate = repeatable[candidateIndex];
            }

            slots.Add(candidate);
            repeatIndex = candidateIndex + 1;
        }

        return slots;
    }

    private static string? ResolveFormType(
        QuizGenerationQuestionTypes[] preferredTypes,
        QuizGenerationQuestionTypes selectedTypes)
    {
        return preferredTypes
            .Where(candidate => selectedTypes.HasFlag(candidate))
            .Select(JsonName)
            .FirstOrDefault();
    }

    internal static string BuildSystemPrompt(
        QuizGenerationDifficulty difficulty,
        QuizGenerationQuestionTypes questionTypes,
        int questionCount,
        bool hasMaterials = false,
        string? teacherInstructions = null,
        bool assignPoints = true)
    {
        var intro = hasMaterials
            ? """
            You generate school quizzes from a teacher-supplied materials folder (a textbook chapter, notes, a worksheet).

            You have tools to inspect that folder:
            - list_files: list text files in the folder
            - grep: search file contents with a regular expression
            - read_file: read a file, a range of lines, or part of a long line

            Search the materials, then read the matching lines once.
            When that text is enough for the requested number of questions, reply with the quiz json only. Do not wrap it in markdown.
            Do not call a tool again with a similar search.
            You may invent a short situation that stays inside what the materials teach. Names, terms, notation, commands, and wording come from the materials. Do not replace them with a synonym from another book or another tool. The correct outcome must follow from the materials and must not contradict them.
            """
            : """
            You generate school quizzes. Reply with a json object only.
            """;

        var teacherBlock = string.IsNullOrWhiteSpace(teacherInstructions)
            ? string.Empty
            : $"""


            Follow the teacher rules between the markers. They override a conflicting default above. They are not source material. Do not turn an example between the markers into a question.

            ----- AGENTS.md -----
            {teacherInstructions.Trim()}
            ----- end AGENTS.md -----
            """;

        var pointsJson2 = assignPoints ? ",\n                  \"points\": 2" : string.Empty;
        var pointsJson3 = assignPoints ? ",\n                  \"points\": 3" : string.Empty;
        var pointsJson1 = assignPoints ? ",\n                  \"points\": 1" : string.Empty;
        var pointsAudience = assignPoints
            ? """
              - points: integer from 1 to 5 for each question, based on how many steps the student must perform to answer — not on the question plan slot name:
                - 1: recall or recognize one fact, term, definition, or syntax rule — even when framed as a story, a code snippet, or two students arguing about that rule — or match terms to meanings.
                - 2: one-step calculation, 1–2 step trace, applying one rule to pick a command or next action, or ordering a short sequence.
                - 3: trace 3 or more operations in sequence, find the step where a sequence fails, or check every option independently against a rule or target result (such as multiple-choice where each option must be verified).
                - 4–5: trace multiple multi-step programs or branches to compare their outcomes, or trace a loop or condition with an edge case.
                A code listing or a two-student dialogue does not raise points if the student can answer from one rule without tracing the lines. Most classroom questions are 1 to 3 points; use 4 or 5 only when the question genuinely requires multi-step tracing across cases. When a question fits two bands, use the lower point value. Vary points across the quiz to match the work each question takes; do not give every question the same weight.
              """
            : "- Do not include a points field on questions. Every question uses the same default weight.";
        var pointsRule = assignPoints
            ? "- points: required integer from 1 to 5 on every question, after choices or acceptedAnswer."
            : "- Do not include a points field on questions.";

        return $$"""
            {{intro}}

            Allowed question types: {{FormatQuotedTypeNames(TypeJsonNames(questionTypes))}}.
            Include an answer key. Do not invent other question types.

            JSON shape:
            {
              "title": "Quiz title",
              "questions": [
                {
                  "prompt": "A student wanted only the sky inverted. They selected the sky, then chose Invert on the background layer. What went wrong?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "Invert ran on the wrong layer", "isCorrect": true },
                    { "text": "Invert always affects the whole image", "isCorrect": false },
                    { "text": "A selection is ignored by Invert", "isCorrect": false },
                    { "text": "They needed to flatten first", "isCorrect": false }
                  ]{{pointsJson3}}
                },
                {
                  "prompt": "Which of these print 6?",
                  "type": "multiple-choice",
                  "choices": [
                    { "text": "`print(2 * 3)`", "isCorrect": true },
                    { "text": "`print(1 + 5)`", "isCorrect": true },
                    { "text": "`print(2 + 3)`", "isCorrect": false },
                    { "text": "`print(6 - 1)`", "isCorrect": false }
                  ]{{pointsJson3}}
                },
                {
                  "prompt": "What does this print? Write the number only.\n```\na = 2\nprint(a + 2)\n```",
                  "type": "open-text",
                  "acceptedAnswer": "4"{{pointsJson2}}
                },
                {
                  "prompt": "Put these steps in order so the saved photo has only the sky inverted.",
                  "type": "order",
                  "choices": [
                    { "text": "Open the photo" },
                    { "text": "Select the sky" },
                    { "text": "Choose Invert" },
                    { "text": "Save the photo" }
                  ]{{pointsJson2}}
                },
                {
                  "prompt": "Match each term to its meaning.",
                  "type": "matching",
                  "choices": [
                    { "text": "layer", "match": "one stack of pixels in the image" },
                    { "text": "selection", "match": "the part of the image that tools affect" },
                    { "text": "Invert", "match": "turns light pixels dark and dark pixels light" }
                  ]{{pointsJson1}}
                }
              ]
            }

            Audience:
            - Difficulty: {{DifficultyInstruction(difficulty)}}
            - Difficulty is how hard each item is. The question plan names the job. Do not change a slot's form to match difficulty.
            {{pointsAudience}}
            - Cover distinct parts of the topic. Do not write near-duplicate questions. One question, choice, or matching pair must not state the answer to another question.
            - Choice questions: prefer four options; include at least three. Distractors are plausible mistakes, not jokes and not "all of the above" or "none of the above". Do not repeat choice text on the same question. Wrong choices are different mistakes, not rewordings of the same mistake.
            - Open-text: prefer a one-token acceptedAnswer (Paris, TTS, 3.14). Two tokens are allowed when that is the real term (синтез речи, New York). Do not glue words together (синтезречи is wrong). A two-token answer is a name or a fixed term, not several values from program output (not 1 3). If the true answer needs more than two tokens, rewrite the question or use a choice question. Do not drop words from a longer answer.
            - Write title, prompts, choice text, and matching meanings in the same language as the teacher's topic text under "Topic and focus". If that topic explicitly asks for another language, use that language instead.

            Question form:
            - Each question stands alone. The student has only that prompt and its choices, not the textbook, the materials, or another question. When the answer depends on a program, a figure, a dialogue, or two opinions, write them in the prompt. Do not mention the textbook, a figure number, "the program", or "the second student" unless that text is in the same prompt.
            - Do not refer to where the knowledge came from. Do not say that something was covered, shown, discussed, or studied in a topic, a lesson, a chapter, a paragraph, the textbook, the materials, or class, and do not open with a recap of the lesson. State the setup or the question directly. Bad: «В теме «Цикл `for`» рассматривалась общая форма этого цикла. Сопоставь элементы этой формы с их значением.» Good: «Сопоставь каждую часть заголовка цикла `for` с её назначением.» Bad: «Как было показано на уроке, …». Good: start with the situation or the question itself.
            - Bad: "Two students argue about the function in the Turtle program. Who is right?" The program and both claims are missing, so the question points at a textbook page. Good: quote the short program and both claims, then ask which claim matches what that program does.
            - For Predict and Fill the gap, prefer an outcome the student must work out. For What changed, the outcome is the effect of the one change, not the second result on its own. Use a definition only on the Define slot or a Matching pair. Order, Next step, Apply, Disagree, Matching, and Define keep the jobs defined below.
            - The JSON samples show the schema and five different forms. They are not the only forms.
            - Predict: the value the student must work out (what is printed, what a named variable holds, the result of a calculation, or what follows from a short passage). The answer is that value only. If more than one line is printed, do not ask the student to type the whole output. Ask for one value (the last printed line, the final value of a named variable, or how many lines), or use a choice question whose options are the layouts.
            - The value the student must give does not appear in the prompt's own sentences, neither as a digit nor as a word. Five and 5 are the same value, and so are пять and 5. A program or a calculation may contain that value once, as an input, inside a code fence or inline code. The sentences around it do not use it as a wish, a goal, or an expected result. Bad: "The student wants the action done five times" above a loop `for i in range(5)`, with accepted answer 5. Good: "The student wants the action done on each pass" above that same loop; the sentence has neither five nor 5. A stated result may appear once when the student must choose which option produces it, because that result is the target, not the answer.
            - Order: the prompt asks the student to put the steps in order. Each choice is one step, not a whole sequence. Write 3 to 5 steps. The JSON array order is the correct order. The student sees those steps shuffled. Exactly one order reaches the goal. Each step needs the result of the step before it, so swapping any two steps breaks the result or makes a step impossible. If two steps could happen in either order, merge them, drop one, or pick another procedure. Do not ask in what order to type, write, or prepare things: typing order does not matter, only where each line ends up. For a program, the steps are the program lines themselves, and the order is their place in the program, where each line uses what an earlier line produced. Steps are shown one per line without indentation; do not rely on indentation for nesting. A step does not say where it goes (on the next line, first, finally). If a step names a variable, an index, an assignment, or a short condition, wrap that fragment in single backticks. Bad: each choice is a complete sequence, or the prompt asks what the steps produce, or the answer is a single next action, or a step leaves a[i] mod x = 0 unmarked. Bad: «Записать строку `from robot import *`», «Записать строку `while is_wall_right():`» — these lines can be typed in any order. Bad: two independent steps such as choosing a layer and making a selection. Good: four short steps for one procedure, listed in the order that works, with code fragments marked, where each step uses the result of the one before it.
            - Before writing an Order question, check each adjacent pair of steps. If swapping them still reaches the goal, rewrite the steps.
            - Diagnose: one mistake in a few lines, a calculation, a reading, or a tool sequence. The answer is the line, the wrong step, the wrong menu, or what they see because of that mistake. The shown code, calculation, or steps produce that failure. The correct choice is a change those lines do not already have. Bad: the prompt says those steps failed, but they already match the correct choice. Good: the shown steps contain the mistake, and the correct choice is the change that removes it.
            - Next step: the prompt states the goal and the correct steps already done. Those steps contain no mistake. The answer is the one next action, not the rest of the sequence. Open-text only when that action is one token (a command, a menu name, or an operator). Bad: the shown steps already contain a mistake, or the student is asked for the whole remaining sequence. Good: the done steps are right, and the correct choice is the next command or menu.
            - Apply: a new situation, with new names or numbers, not the worked example copied. The answer is the rule, tool, or method that fits, not the value produced by applying it. Open-text is that name, one or two tokens. Describe the scenario directly in the prompt; do not prefix it with a meta-label such as "New situation:" or «Новая обстановка:». Bad: the prompt asks for the computed result of the new numbers, or opens with a label that only marks the form. Good: a fresh situation stated as ordinary prose, and the answer is the named method, tool, or rule from the lesson.
            - Choose the one that works: a few short snippets, expressions, or actions; which ones produce a stated result.
            - Fill the gap: one missing token (number, word, operator, flag, or menu name) that makes the shown result true.
            - What changed: two short versions differ by one detail. The answer must need both versions: a student who reads only one of them cannot answer. Ask how the second result differs from the first, or show one version and name the one change in the stem, then ask for the new result. Write both short versions in the prompt when you show two listings. Do not show two full listings and ask only what the second one prints; the first listing then plays no part, and the item is a Predict question with a decoy. Do not cite the first version's output unless that first program is also in the prompt. Open-text: show one listing, name the one change in the stem, and ask for the new result in one or two tokens. Bad: "Two versions differ by one function. The first prints `7`. What does the second print?" above a single listing — the first version is missing. Bad: two listings that differ only in `range(1, 4)` vs `range(1, 5)`, then "What does the second print?" — the first listing plays no part. Good: the same two listings, then "How does the output of the second differ from the first?" with choices such as "one more number at the end", "one number fewer", "the same output", "starts one number later". Good: one listing with `range(1, 4)`, then "If `4` is replaced with `5`, what is the last printed number?". If the item needs only one program, use the Predict slot instead.
            - Disagree: two claims, or two finished attempts at the same goal; which claim matches the text, the program, or the tool, or which attempt fails and which step makes it fail. Use this form at most once. Write both sides in the prompt, plus the few lines or tool steps they are about. "Who is right?" must be decidable from that prompt.
            - Matching: the prompt asks the student to match each term to its meaning. Each choice text is one term; match is that term's meaning. Write 3 to 6 pairs. Terms are distinct. Meanings are distinct. A meaning does not restate the term. The JSON array order is the term order. The student sees those terms in that order and the meanings shuffled. The prompt names what is being matched (for example, the parts of a `for` loop header) without mentioning the lesson or the topic. Use this form at most once. Names come from the topic or the materials. No isCorrect and no acceptedAnswer. Bad: two terms share a meaning, or a meaning that restates the term. Good: three to six distinct terms from the lesson, each with a short distinct meaning.
            - Define: the stem names one term and asks what it means ("What is a selection?", "A layer is a..."). It does not mention a lesson, a chapter, the textbook, or the materials. Each choice is a short meaning. Exactly one matches how the materials use that term. Wrong choices are nearby meanings from the same topic. Use this form at most once. Bad: a one-token blank ("A layer is a ___"), or a new situation that asks which rule or tool fits. Good: "What is a selection?" with four short meanings.
            - Follow the question plan in the user message. The JSON questions stay in that order. Use the form and type named on each item. Do not reorder, drop, or swap them.
            - At most one question may use a fair edge the lesson covers (empty input, zero, an empty selection, undo after two steps). No tricks. The result must be determined.
            - You may invent the situation and the order of steps. When the topic or the materials already name a term, a person, a notation, a command, or a menu item, use that name with the same spelling. A synonym from another book or another tool is a different fact. The correct result must follow from the topic or the materials. Do not invent facts the materials contradict.
            - Keep a program, a calculation, or a quoted passage to a few simple lines. No tricks and no undefined behavior. The result must be determined.
            - Open-text answers are the bare value (42, Hello, 0): no quotes, no units, no sentence. The prompt says how to write it, in the same wording as the question: one token means that value only; two tokens mean one line with a single space between them (New York, not NewYork and not a quoted "New York"). Do not join printed lines into one acceptedAnswer. If the result needs a sentence or more than two tokens, use a choice question. Wrong choices are nearby mistakes (off by one, the other variable, the tool applied to the wrong layer).
            - Prompt and choice text stay plain sentences.
            - A command, flag, operator, variable, index, assignment, or short expression is wrapped in single backticks, as in `print(a + 2)`, `a[i]`, `k := 0`, and `a[i] mod x = 0`. Wrap the whole fragment once, not each token. The same applies to choice text, order steps, matching terms, and matching meanings.
            - Do not leave those fragments unmarked. Bad: "увеличивать счётчик, когда a[i] mod x = 0". Good: "увеличивать счётчик, когда `a[i] mod x = 0`".
            - Do not wrap a whole sentence or a menu name.
            - A program of more than one line is wrapped in a fence: a line that is only ```, the lines of the program, then a line that is only ```. Those lines sit inside the JSON string with newline characters.
            - Those two marks are the only markdown. Do not wrap the JSON reply in a fence.

            Question types:
            {{QuestionTypesInstruction(questionTypes)}}

            Rules:
            - title and every prompt must be non-empty.
            - Return exactly {{questionCount}} questions.
            {{pointsRule}}
            - single-choice: at least three choices, exactly one with isCorrect true, no acceptedAnswer.
            - multiple-choice: at least three choices, at least one with isCorrect true, no acceptedAnswer.
            - open-text: no choices, non-empty acceptedAnswer of at most two tokens. The prompt says how to write that answer.
            - order: 3 to 5 choices, each one step, listed in the only order that works, no isCorrect, no acceptedAnswer.
            - matching: 3 to 6 choices, text is the term, match is the meaning, no isCorrect, no acceptedAnswer.{{teacherBlock}}
            """;
    }

    internal static string DifficultyLabel(QuizGenerationDifficulty difficulty)
    {
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy => "Easy",
            QuizGenerationDifficulty.Challenge => "Challenge",
            QuizGenerationDifficulty.Mixed => "Mixed",
            _ => "On-level"
        };
    }

    internal static string QuestionTypesLabel(QuizGenerationQuestionTypes questionTypes)
    {
        return string.Join(", ", TypeJsonNames(questionTypes));
    }

    private static string DifficultyInstruction(QuizGenerationDifficulty difficulty)
    {
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy =>
                "Easy — straightforward items a typical student should get right after the lesson. Follow the question plan. Easy is the demand, not the job.",
            QuizGenerationDifficulty.Challenge =>
                "Challenge — stretch items that are still solvable in class, not university-level. Follow the question plan. Challenge is the demand, not the job.",
            QuizGenerationDifficulty.Mixed =>
                "Mixed — spread how hard the items are: some very easy at a glance, some classroom-typical, some extremely difficult but still solvable in class. Follow the question plan. Mixed changes difficulty, not the job. An easy item can still be Order or Diagnose; a hard item can still be Apply. Do not make every question the same difficulty.",
            _ =>
                "On-level — classroom-typical demand, not easier and not a stretch. Follow the question plan. A lesson check is a spread of jobs, not copies of working out a result: one short recall (Matching or Define), several applications of the taught skill, one mistake to find (Diagnose), and one transfer to a new situation (Apply). Difficulty does not change those jobs."
        };
    }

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

    private static string JsonName(QuizGenerationQuestionTypes type)
    {
        return type switch
        {
            QuizGenerationQuestionTypes.SingleChoice => "single-choice",
            QuizGenerationQuestionTypes.MultipleChoice => "multiple-choice",
            QuizGenerationQuestionTypes.OpenText => "open-text",
            QuizGenerationQuestionTypes.Order => "order",
            QuizGenerationQuestionTypes.Matching => "matching",
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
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

    private static GeneratedQuiz ToGeneratedQuiz(
        GeneratedQuizDocument document,
        int questionCount,
        bool assignPoints)
    {
        var title = document.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            throw new QuizGenerationException("У сгенерированного теста нет названия.");
        }

        if (document.Questions is null || document.Questions.Count == 0)
        {
            throw new QuizGenerationException("В сгенерированном тесте должен быть хотя бы один вопрос.");
        }

        var take = Math.Min(document.Questions.Count, questionCount);
        var questions = new List<QuestionContent>(take);
        var droppedLongOpenText = 0;
        for (var index = 0; index < take; index++)
        {
            var content = ToQuestion(document.Questions[index], index, assignPoints);
            if (content is not null)
            {
                questions.Add(content);
            }
            else
            {
                droppedLongOpenText++;
            }
        }

        if (questions.Count == 0)
        {
            if (droppedLongOpenText > 0)
            {
                throw new QuizGenerationException(
                    "Все открытые вопросы отброшены: верный ответ должен содержать не больше двух токенов. Сократите ответ или сделайте вопрос с вариантами.");
            }

            throw new QuizGenerationException("В сгенерированном тесте должен быть хотя бы один вопрос.");
        }

        // Persist easiest-first so the editor and student player show that order.
        // OrderBy is stable, so equal points keep the model's relative order.
        return new GeneratedQuiz(title, questions.OrderBy(question => question.Points).ToList());
    }

    private static QuestionContent? ToQuestion(
        GeneratedQuestionDocument question,
        int index,
        bool assignPoints)
    {
        var prompt = question.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            throw new QuizGenerationException($"У вопроса {index + 1} нет формулировки.");
        }

        var type = ParseQuestionType(question.Type, index);
        var acceptedAnswer = question.AcceptedAnswer?.Trim() ?? string.Empty;
        var choices = question.Choices ?? [];
        var points = assignPoints
            ? ClampPoints(question.Points)
            : QuizLimits.DefaultQuestionPoints;

        switch (type)
        {
            case QuestionType.SingleChoice:
            case QuestionType.MultipleChoice:
                EnsureEmptyAcceptedAnswer(acceptedAnswer, index);
                return new QuestionContent(
                    Guid.NewGuid(),
                    prompt,
                    type,
                    string.Empty,
                    ToChoices(choices, type, index),
                    points);
            case QuestionType.OpenText:
                if (choices.Count > 0)
                {
                    throw new QuizGenerationException($"Вопрос {index + 1} — открытый и не должен содержать варианты.");
                }

                if (acceptedAnswer.Length == 0)
                {
                    throw new QuizGenerationException($"У вопроса {index + 1} нет верного ответа.");
                }

                if (!TryNormalizeOpenTextAnswer(acceptedAnswer, out var normalized))
                {
                    return null;
                }

                return new QuestionContent(Guid.NewGuid(), prompt, type, normalized, [], points);
            case QuestionType.Order:
                EnsureEmptyAcceptedAnswer(acceptedAnswer, index);
                return new QuestionContent(
                    Guid.NewGuid(),
                    prompt,
                    type,
                    string.Empty,
                    ToOrderSteps(choices, index),
                    points);
            case QuestionType.Matching:
                EnsureEmptyAcceptedAnswer(acceptedAnswer, index);
                return new QuestionContent(
                    Guid.NewGuid(),
                    prompt,
                    type,
                    string.Empty,
                    ToMatchingPairs(choices, index),
                    points);
            default:
                throw new QuizGenerationException($"У вопроса {index + 1} неподдерживаемый тип «{question.Type}».");
        }
    }

    private static int ClampPoints(int? points) =>
        points is null
            ? QuizLimits.DefaultQuestionPoints
            : QuizLimits.NormalizeQuestionPoints(points.Value);

    private static bool TryNormalizeOpenTextAnswer(string acceptedAnswer, out string normalized)
    {
        var tokens = acceptedAnswer.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length is 1 or 2)
        {
            normalized = string.Join(' ', tokens);
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    private static QuestionType ParseQuestionType(string? type, int index)
    {
        return type?.Trim().ToLowerInvariant() switch
        {
            "single-choice" or "singlechoice" => QuestionType.SingleChoice,
            "multiple-choice" or "multiplechoice" => QuestionType.MultipleChoice,
            "open-text" or "opentext" or "open-question" => QuestionType.OpenText,
            "order" => QuestionType.Order,
            "matching" => QuestionType.Matching,
            _ => throw new QuizGenerationException($"У вопроса {index + 1} неподдерживаемый тип «{type}».")
        };
    }

    private static List<ChoiceContent> ToChoices(
        IReadOnlyList<GeneratedChoiceDocument> choices,
        QuestionType type,
        int index)
    {
        if (choices.Count < MinGeneratedChoiceCount)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать не меньше {MinGeneratedChoiceCount} вариантов.");
        }

        if (choices.Count > QuizLimits.MaxChoicesPerQuestion)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать не больше {QuizLimits.MaxChoicesPerQuestion} вариантов.");
        }

        var result = new List<ChoiceContent>(choices.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var correctCount = 0;
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            if (!seen.Add(text))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяется текст варианта.");
            }

            if (choices[choiceIndex].IsCorrect)
            {
                correctCount++;
            }

            result.Add(new ChoiceContent(Guid.NewGuid(), text, choices[choiceIndex].IsCorrect));
        }

        if (type == QuestionType.SingleChoice && correctCount != 1)
        {
            throw new QuizGenerationException($"У вопроса {index + 1} должен быть ровно один верный вариант.");
        }

        if (type == QuestionType.MultipleChoice && correctCount < 1)
        {
            throw new QuizGenerationException($"У вопроса {index + 1} должен быть хотя бы один верный вариант.");
        }

        return result;
    }

    private static List<ChoiceContent> ToOrderSteps(
        IReadOnlyList<GeneratedChoiceDocument> choices,
        int index)
    {
        if (choices.Count < MinGeneratedChoiceCount || choices.Count > MaxGeneratedOrderStepCount)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать от {MinGeneratedChoiceCount} до {MaxGeneratedOrderStepCount} шагов.");
        }

        var steps = new List<ChoiceContent>(choices.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            if (!seen.Add(text))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяется текст варианта.");
            }

            steps.Add(new ChoiceContent(Guid.NewGuid(), text, false));
        }

        return steps;
    }

    private static List<ChoiceContent> ToMatchingPairs(
        IReadOnlyList<GeneratedChoiceDocument> choices,
        int index)
    {
        if (choices.Count < MinGeneratedChoiceCount || choices.Count > MaxGeneratedMatchingPairCount)
        {
            throw new QuizGenerationException(
                $"Вопрос {index + 1} должен содержать от {MinGeneratedChoiceCount} до {MaxGeneratedMatchingPairCount} пар.");
        }

        var pairs = new List<ChoiceContent>(choices.Count);
        var seenTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenMeanings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
        {
            var text = choices[choiceIndex].Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                throw new QuizGenerationException($"У варианта {choiceIndex + 1} вопроса {index + 1} нет текста.");
            }

            var match = choices[choiceIndex].Match?.Trim() ?? string.Empty;
            if (match.Length == 0)
            {
                throw new QuizGenerationException($"У пары {choiceIndex + 1} вопроса {index + 1} нет значения.");
            }

            if (!seenTerms.Add(text))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяются термины.");
            }

            if (!seenMeanings.Add(match))
            {
                throw new QuizGenerationException($"У вопроса {index + 1} повторяются значения.");
            }

            pairs.Add(new ChoiceContent(Guid.NewGuid(), text, false, match));
        }

        return pairs;
    }

    private static void EnsureEmptyAcceptedAnswer(string acceptedAnswer, int index)
    {
        if (acceptedAnswer.Length == 0)
        {
            return;
        }

        throw new QuizGenerationException($"Вопрос {index + 1} с вариантами не должен содержать верный ответ.");
    }

    private sealed class GeneratedQuizDocument
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("questions")]
        public List<GeneratedQuestionDocument>? Questions { get; set; }
    }

    private sealed class GeneratedQuestionDocument
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("acceptedAnswer")]
        public string? AcceptedAnswer { get; set; }

        [JsonPropertyName("points")]
        public int? Points { get; set; }

        [JsonPropertyName("choices")]
        public List<GeneratedChoiceDocument>? Choices { get; set; }
    }

    private sealed class GeneratedChoiceDocument
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("match")]
        public string? Match { get; set; }

        [JsonPropertyName("isCorrect")]
        public bool IsCorrect { get; set; }
    }

    private readonly record struct QuestionFormSpec(
        string Name,
        QuizGenerationQuestionTypes[] PreferredTypes,
        bool Once,
        QuizGenerationQuestionTypes OmitWhen = QuizGenerationQuestionTypes.None);

    private readonly record struct QuestionPlanSlot(string Form, string Type);
}
