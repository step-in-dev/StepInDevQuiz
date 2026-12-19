using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizVariantService : IQuizVariantService
{
    private static readonly System.Text.Json.Serialization.Metadata.JsonTypeInfo<List<VariantSourceQuestionPayload>>
        SourceListTypeInfo = CreateSourceListTypeInfo();

    private readonly ILlmChatClient _chatClient;

    private static System.Text.Json.Serialization.Metadata.JsonTypeInfo<List<VariantSourceQuestionPayload>>
        CreateSourceListTypeInfo()
    {
        var options = new JsonSerializerOptions(VariantSourceJsonContext.Default.Options)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        return (System.Text.Json.Serialization.Metadata.JsonTypeInfo<List<VariantSourceQuestionPayload>>)
            options.GetTypeInfo(typeof(List<VariantSourceQuestionPayload>));
    }

    public QuizVariantService(ILlmChatClient chatClient)
    {
        _chatClient = chatClient;
    }

    public async Task<QuizVariantResult> CreateVariant(
        QuizVariantRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Source);
        ArgumentNullException.ThrowIfNull(settings);

        var source = request.Source;
        var readiness = QuizContentReadiness.Evaluate(source);
        if (readiness.Count > 0)
        {
            var first = readiness[0].Message;
            throw new QuizGenerationException(
                string.IsNullOrWhiteSpace(first)
                    ? "Сначала доведите тест до готовности: нужны формулировки и ответы."
                    : first);
        }

        if (source.Questions.Count == 0)
        {
            throw new QuizGenerationException("В тесте должен быть хотя бы один вопрос.");
        }

        var configured = LlmGenerationHelper.RequireConfigured(settings);

        var imageSlots = new List<(int Index, QuestionContent Question)>();
        var textSlots = new List<(int Index, QuestionContent Question)>();
        for (var index = 0; index < source.Questions.Count; index++)
        {
            var question = source.Questions[index];
            if (!string.IsNullOrWhiteSpace(question.ImageId))
            {
                imageSlots.Add((index, question));
            }
            else
            {
                textSlots.Add((index, question));
            }
        }

        if (textSlots.Count == 0)
        {
            throw new QuizGenerationException(
                "Все вопросы этого теста содержат изображение. Вариант для таких вопросов не создаётся.");
        }

        var materialSession = LlmGenerationHelper.CreateMaterialSession(
            request.Materials,
            toolProgress);
        var (draft, materialExcerpts) = await DraftVariantAsync(
            configured,
            materialSession,
            source,
            textSlots,
            imageSlots,
            toolProgress,
            cancellationToken);

        var sources = new QuestionContent?[source.Questions.Count];
        foreach (var (index, question) in textSlots)
        {
            sources[index] = question;
        }

        var audited = await GeneratedQuizAuditor.AuditDraftsAsync(
            draft.Slots,
            _chatClient,
            configured,
            new QuizAuditOptions(
                toolProgress,
                materialSession.TeacherInstructions,
                sources,
                (index, candidate) => AcceptAuditRewrite(sources, index, candidate),
                Context: new QuizAuditContext(
                    Topic: source.Title?.Trim(),
                    MaterialExcerpts: materialExcerpts)),
            cancellationToken);

        return CollectVariantResult(draft, audited, imageSlots.Count);
    }

    private static QuizVariantResult CollectVariantResult(
        QuizAuditDraft draft,
        IReadOnlyList<QuestionContent?> audited,
        int copiedImageQuestions)
    {
        var surviving = new List<QuestionContent>(draft.Slots.Count);
        var survivingText = 0;
        for (var index = 0; index < draft.Slots.Count; index++)
        {
            if (audited[index] is { } question)
            {
                surviving.Add(question);
                if (!draft.Slots[index].IsPreservedImage)
                {
                    survivingText++;
                }
            }
        }

        if (survivingText == 0)
        {
            var firstError = draft.Slots
                .Where(slot => !slot.IsPreservedImage)
                .Select(slot => slot.ValidationError)
                .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
            throw new QuizGenerationException(
                firstError ?? "В сгенерированном тесте должен быть хотя бы один вопрос.");
        }

        return new QuizVariantResult(new GeneratedQuiz(draft.Title, surviving), copiedImageQuestions);
    }

    private async Task<(QuizAuditDraft Draft, string? MaterialExcerpts)> DraftVariantAsync(
        LlmSettings configured,
        MaterialSession materialSession,
        QuizContent source,
        List<(int Index, QuestionContent Question)> textSlots,
        List<(int Index, QuestionContent Question)> imageSlots,
        IProgress<LlmToolActivity>? toolProgress,
        CancellationToken cancellationToken)
    {
        if (textSlots.Count >= QuizShardPartitioner.DraftShardThreshold)
        {
            return await QuizVariantParallelDraft.DraftAsync(
                _chatClient,
                configured,
                materialSession,
                source,
                textSlots,
                toolProgress,
                cancellationToken);
        }

        var systemPrompt = BuildSystemPrompt(
            materialSession.HasMaterials,
            materialSession.TeacherInstructions);
        var userPrompt = BuildUserPrompt(
            source.Title,
            textSlots,
            materialSession.HasMaterials,
            materialSession.InlineFileList);
        var draft = await LlmGenerationHelper.CompleteWithRepairAsync(
            _chatClient,
            new LlmCompletionRequest(systemPrompt, userPrompt, configured, materialSession.Tools, toolProgress)
            {
                SessionLabel = "Variant"
            },
            content => GeneratedQuizDraftParser.ParseVariantDraft(content, source, textSlots, imageSlots),
            LlmRepairKind.Variant,
            cancellationToken);
        return (draft, materialSession.CapturedMaterialExcerpts);
    }

    internal static string BuildSystemPrompt(
        bool hasMaterials,
        string? teacherInstructions,
        bool shardAssignment = false,
        bool excerptsProvided = false)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules("stop searching and work from the source questions alone");
        var intro = VariantSystemIntro(hasMaterials, excerptsProvided, searchRules);

        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        var jsonShape = GeneratedQuizWritingRules.JsonShapeExample(
            includePoints: false,
            includeTitle: !shardAssignment);
        var countRule = shardAssignment
            ? "- Return exactly the assigned number of questions in the same order and with the same type string as the assigned source list. Do not include a points field (copied from source)."
            : "- Return the exact requested count in the same order and with the same type string as the source list. Do not include a points field (copied from source).";
        var titleRule = shardAssignment
            ? "- Every prompt must be non-empty. Include a title only when the Assignment line asks for one."
            : "- title and every prompt must be non-empty.";

        return $$"""
            {{intro}}

            For every source question, write one parallel question testing the same skill, form (predict, diagnose, apply, order, match, etc.), type, and difficulty, in the same language as the source questions.
            Change numbers, names, values, or situation so the answer differs when it is a computed value or scenario outcome; do not merely reword the prompt, and do not test the same fact twice.
            Each question stands alone: write any program, table, figure text, or dialogue in the prompt, and never refer to a textbook, lesson, chapter, or "the materials".

            Sources of truth (in order):
            1. The source questions — their terms, notation, commands, and facts are correct by definition (keep exact spelling).
            2. The materials, when they cover the point.
            3. Nothing else — do not bring in external terms, commands, or facts, and never contradict the source or materials.

            When the rules conflict, keep this priority:
            1. Every answer is correct and matches the source and materials.
            2. The question tests the same skill at the same difficulty.
            3. The answer differs from the source (never make an answer wrong or flip a true option just to differ).

            JSON shape:
            {{jsonShape}}

            {{GeneratedQuizWritingRules.SharedStyle}}
            {{GeneratedQuizWritingRules.DomainPedagogyRules}}
            {{GeneratedQuizWritingRules.OrderAndMatchingStyle}}

            Rules:
            {{countRule}}
            - Every non-matching prompt must differ from the source prompt; matching may keep the stem when pairs differ.
            - open-text: computed values must differ; a fixed term may stay the same (or switch to a sibling term from the source/materials) when the stem is rewritten. Keep the same answer kind as any source openTextRule (copied onto the variant automatically): `numeric` = bare number on a similar scale, `program-output` = exact printed lines/spacing, `caseSensitive` = exact letter case.
            - single-choice: prefer a different correct option; a fixed lesson term may stay the same (or switch to a sibling term) when the stem and distractors are rewritten.
            - multiple-choice: the set of correct option texts must differ from the source (swap in another true item of the same category, or flip a true option into a nearby mistake and a distractor into a true fact — every option accurately marked).
            - order: steps must differ from the source (prefer a parallel procedure; rewording the same procedure's steps is acceptable when no other exists).
            - matching: pairs must differ from the source (replace at least one term when the topic/materials allow, otherwise reword meanings accurately).
            {{GeneratedQuizWritingRules.TypeConstraints}}
            {{titleRule}}{{teacherBlock}}
            """;
    }

    private static string VariantSystemIntro(bool hasMaterials, bool excerptsProvided, string searchRules)
    {
        if (hasMaterials)
        {
            return $"""
                You rewrite a ready school quiz into a parallel variant. The teacher may supply a materials folder.

                {MaterialPromptGuidance.ToolCatalogBlock}

                {searchRules}
                Use the materials only to keep the same terms, notation, and commands. Do not invent synonyms from another book. When the materials are enough, reply with the quiz json only. Do not wrap it in markdown.
                """;
        }

        if (excerptsProvided)
        {
            return """
                You rewrite a ready school quiz into a parallel variant. Reply with a json object only.
                Names, terms, notation, and commands come from the source questions and the materials excerpts in the user message. Do not bring in terms from other books, tools, or languages.
                """;
        }

        return """
            You rewrite a ready school quiz into a parallel variant. Reply with a json object only.
            The source questions are the only reference for terms, notation, and facts. Do not bring in terms from other books, tools, or languages.
            """;
    }

    internal static string BuildUserPrompt(
        string sourceTitle,
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots,
        bool hasMaterials,
        string? materialFilesSummary = null,
        bool shardAssignment = false)
    {
        var materials = hasMaterials
            ? MaterialPromptGuidance.FormatUserMaterialsBlock(
                "Keep terms and notation from those files.",
                materialFilesSummary)
            : string.Empty;

        var builder = new StringBuilder();
        builder.Append("Source title: ").Append(sourceTitle.Trim()).AppendLine();
        if (shardAssignment)
        {
            builder.Append("Total questions to rewrite: ")
                .Append(textSlots.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .AppendLine(" (rewrite only your assigned subset below).");
        }
        else
        {
            builder.Append("Number of questions to rewrite: ")
                .Append(textSlots.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .AppendLine();
        }

        builder.Append(materials);
        builder.AppendLine();
        builder.AppendLine("Rewrite each question below into a parallel item. Keep type and skill. Change numbers, names, and situation so the answer differs.");
        builder.AppendLine(shardAssignment
            ? "Source questions (JSON array; rewrite only the assigned items; other questions are read-only context):"
            : "Source questions (JSON array; reply with a quiz object whose questions array matches this length and order):");
        builder.AppendLine(SerializeSourceQuestions(textSlots));
        return builder.ToString().TrimEnd();
    }

    internal static string SerializeSourceQuestions(
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots)
    {
        var items = new List<VariantSourceQuestionPayload>(textSlots.Count);
        for (var i = 0; i < textSlots.Count; i++)
        {
            var question = textSlots[i].Question;
            items.Add(ToSourcePayload(i + 1, question));
        }

        return JsonSerializer.Serialize(items, SourceListTypeInfo);
    }

    private static VariantSourceQuestionPayload ToSourcePayload(int number, QuestionContent question)
    {
        var type = GeneratedQuizParser.ToJsonTypeName(question.Type);
        return question.Type switch
        {
            QuestionType.OpenText => new VariantSourceQuestionPayload(
                number,
                type,
                question.Prompt,
                AcceptedAnswer: question.AcceptedAnswer,
                OpenTextRule: ToSourceOpenTextRule(question)),
            QuestionType.Matching => new VariantSourceQuestionPayload(
                number,
                type,
                question.Prompt,
                Choices: question.Choices
                    .Select(choice => new VariantSourceChoicePayload(choice.Text, Match: choice.Match))
                    .ToList()),
            QuestionType.Order => new VariantSourceQuestionPayload(
                number,
                type,
                question.Prompt,
                Choices: question.Choices
                    .Select(choice => new VariantSourceChoicePayload(choice.Text))
                    .ToList()),
            _ => new VariantSourceQuestionPayload(
                number,
                type,
                question.Prompt,
                Choices: question.Choices
                    .Select(choice => new VariantSourceChoicePayload(choice.Text, IsCorrect: choice.IsCorrect))
                    .ToList())
        };
    }

    private static VariantSourceOpenTextRulePayload? ToSourceOpenTextRule(QuestionContent question)
    {
        if (PreserveOpenTextRule(question) is not { } normalized)
        {
            return null;
        }

        return new VariantSourceOpenTextRulePayload(
            GeneratedOpenTextParser.ToJsonModeName(normalized.Mode),
            normalized.CaseSensitive ? true : null,
            normalized.IgnoreWhitespace ? true : null,
            normalized.NumericTolerance);
    }

    private static bool AcceptAuditRewrite(
        QuestionContent?[] sources,
        int index,
        QuestionContent candidate)
    {
        if ((uint)index >= (uint)sources.Length || sources[index] is not { } source)
        {
            return true;
        }

        try
        {
            if (source.Type != QuestionType.Matching)
            {
                EnsurePromptDiffers(source, candidate, index);
            }

            EnsureAnswerDiffers(source, candidate, index);
            return true;
        }
        catch (QuizGenerationException)
        {
            return false;
        }
    }

    internal static void EnsurePromptDiffers(QuestionContent source, QuestionContent variant, int index)
    {
        if (string.Equals(source.Prompt.Trim(), variant.Prompt.Trim(), StringComparison.Ordinal))
        {
            throw new QuizGenerationException(
                $"У вопроса {index + 1} формулировка совпадает с исходной. Измените ситуацию или числа.");
        }
    }

    internal static void EnsureAnswerDiffers(QuestionContent source, QuestionContent variant, int index)
    {
        switch (source.Type)
        {
            case QuestionType.OpenText:
            case QuestionType.SingleChoice:
                // Fixed lesson terms (definitions, commands) may keep the same answer
                // when the stem already differs — checked by EnsurePromptDiffers above.
                break;
            case QuestionType.MultipleChoice:
            {
                var sourceCorrect = CorrectChoiceTexts(source);
                var variantCorrect = CorrectChoiceTexts(variant);
                if (sourceCorrect.SetEquals(variantCorrect))
                {
                    throw new QuizGenerationException(
                        $"У вопроса {index + 1} набор верных вариантов совпадает с исходным. Измените ответы.");
                }

                break;
            }
            case QuestionType.Order:
            {
                // Compare canonical bodies (indent folded out) so a source step
                // written with spaces inside backticks still matches its variant form.
                var sourceSteps = source.Choices
                    .Select(choice => OrderStepIndentation.Split(choice.Text).Body.Trim())
                    .ToList();
                var variantSteps = variant.Choices
                    .Select(choice => OrderStepIndentation.Split(choice.Text).Body.Trim())
                    .ToList();
                if (sourceSteps.SequenceEqual(variantSteps, StringComparer.OrdinalIgnoreCase))
                {
                    throw new QuizGenerationException(
                        $"У вопроса {index + 1} шаги совпадают с исходными. Измените процедуру или формулировки шагов.");
                }

                break;
            }
            case QuestionType.Matching:
            {
                var sourcePairs = MatchingPairKeys(source);
                var variantPairs = MatchingPairKeys(variant);
                if (sourcePairs.SetEquals(variantPairs))
                {
                    throw new QuizGenerationException(
                        $"У вопроса {index + 1} пары совпадают с исходными. Выберите другие термины или значения.");
                }

                break;
            }
        }
    }

    internal static OpenTextRule? PreserveOpenTextRule(QuestionContent source)
    {
        if (source.Type != QuestionType.OpenText || source.OpenTextRule is not { } rule)
        {
            return null;
        }

        return new OpenTextRule(
            rule.Mode,
            rule.CaseSensitive,
            rule.IgnoreWhitespace,
            rule.NumericTolerance).NormalizeForStorage();
    }

    internal static (int Lines, int Chars) ProgramOutputLimits(QuestionContent source)
    {
        var answer = (source.AcceptedAnswer ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        return (
            Math.Max(GeneratedOpenTextParser.MaxGeneratedProgramOutputLines, answer.Split('\n').Length + 2),
            Math.Max(GeneratedOpenTextParser.MaxGeneratedProgramOutputChars, answer.Length * 2));
    }

    private static HashSet<string> CorrectChoiceTexts(QuestionContent question) =>
        question.Choices
            .Where(choice => choice.IsCorrect)
            .Select(choice => choice.Text.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static HashSet<string> MatchingPairKeys(QuestionContent question) =>
        question.Choices
            .Select(choice => $"{choice.Text.Trim()}\u001f{choice.Match.Trim()}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
