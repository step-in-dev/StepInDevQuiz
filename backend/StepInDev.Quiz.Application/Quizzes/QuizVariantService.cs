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

        var (tools, teacherInstructions, hasMaterials) = LlmGenerationHelper.CreateMaterialSession(
            request.MaterialsFolderPath,
            toolProgress);
        var systemPrompt = BuildSystemPrompt(hasMaterials, teacherInstructions);
        var userPrompt = BuildUserPrompt(source.Title, textSlots, hasMaterials);
        var variant = await LlmGenerationHelper.CompleteWithRepairAsync(
            _chatClient,
            new LlmCompletionRequest(systemPrompt, userPrompt, configured, tools, toolProgress),
            content => ParseAndValidate(content, source, textSlots, imageSlots),
            LlmRepairKind.Variant,
            cancellationToken);

        var sources = new QuestionContent?[variant.Questions.Count];
        foreach (var (index, question) in textSlots)
        {
            sources[index] = question;
        }

        var audited = await GeneratedOrderQuestionAuditor.AuditAsync(
            variant.Questions,
            _chatClient,
            configured,
            new OrderQuestionAuditOptions(
                toolProgress,
                teacherInstructions,
                sources,
                (index, candidate) => AcceptOrderRewrite(sources, index, candidate)),
            cancellationToken);
        return new QuizVariantResult(variant with { Questions = audited }, imageSlots.Count);
    }

    internal static GeneratedQuiz ParseAndValidate(
        string? content,
        QuizContent source,
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots,
        IReadOnlyList<(int Index, QuestionContent Question)> imageSlots)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        var document = GeneratedQuizParser.DeserializeDocument(content);
        var title = document.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            title = QuizVariantTitle.BaseTitle(source.Title);
        }

        if (document.Questions is null || document.Questions.Count != textSlots.Count)
        {
            throw new QuizGenerationException(
                $"Вариант должен содержать ровно {textSlots.Count} вопрос(ов) без изображения.");
        }

        var generatedBySlot = new QuestionContent?[source.Questions.Count];
        for (var i = 0; i < textSlots.Count; i++)
        {
            var (sourceIndex, sourceQuestion) = textSlots[i];
            var enforcedRule = PreserveOpenTextRule(sourceQuestion);
            var (maxOutputLines, maxOutputChars) = ProgramOutputLimits(sourceQuestion);
            var parsed = GeneratedQuizParser.ToQuestion(
                document.Questions[i],
                i,
                assignPoints: true,
                dropLongOpenText: false,
                enforcedOpenTextRule: enforcedRule ?? new OpenTextRule(),
                maxProgramOutputLines: maxOutputLines,
                maxProgramOutputChars: maxOutputChars)
                ?? throw new QuizGenerationException($"У вопроса {i + 1} нет формулировки.");

            if (parsed.Type != sourceQuestion.Type)
            {
                throw new QuizGenerationException(
                    $"У вопроса {i + 1} тип должен остаться «{GeneratedQuizParser.ToJsonTypeName(sourceQuestion.Type)}».");
            }

            if (sourceQuestion.Type != QuestionType.Matching)
            {
                EnsurePromptDiffers(sourceQuestion, parsed, i);
            }

            EnsureAnswerDiffers(sourceQuestion, parsed, i);

            generatedBySlot[sourceIndex] = parsed with
            {
                Points = sourceQuestion.Points,
                OpenTextRule = enforcedRule
            };
        }

        foreach (var (index, question) in imageSlots)
        {
            generatedBySlot[index] = GeneratedQuizParser.CloneWithNewIds(question);
        }

        var questions = new List<QuestionContent>(source.Questions.Count);
        for (var index = 0; index < generatedBySlot.Length; index++)
        {
            questions.Add(generatedBySlot[index]
                ?? throw new QuizGenerationException($"Не удалось собрать вопрос {index + 1}."));
        }

        return new GeneratedQuiz(title, questions);
    }

    internal static string BuildSystemPrompt(bool hasMaterials, string? teacherInstructions)
    {
        var intro = hasMaterials
            ? """
            You rewrite a ready school quiz into a parallel variant. The teacher may supply a materials folder.

            You have tools to inspect that folder:
            - list_files: list text files in the folder
            - grep: search file contents with a regular expression
            - read_file: read a file, a range of lines, or part of a long line

            Use the materials only to keep the same terms, notation, and commands. Do not invent synonyms from another book. When the materials are enough, reply with the quiz json only. Do not wrap it in markdown.
            If the materials do not cover a question, stop searching and work from the source question alone. Do not call a tool again with a similar search.
            """
            : """
            You rewrite a ready school quiz into a parallel variant. Reply with a json object only.
            The source questions are the only reference for terms, notation, and facts. Do not bring in terms from other books, tools, or languages.
            """;

        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        var jsonShape = GeneratedQuizWritingRules.JsonShapeExample(includePoints: false);

        return $$"""
            {{intro}}

            For every source question, write one parallel question that tests the same skill.
            Keep the same type and the same job the original question does (predict a result, diagnose a mistake, apply a rule, order steps, match terms, and so on).
            Keep the same difficulty. Change the numbers, names, variable values, and situation so the correct answer is different when that answer is a computed value or a chosen scenario outcome.
            When the correct answer is a fixed term from the source questions or the materials (a definition, a command name, a menu item), rewrite the stem and the wrong choices; the correct option text may stay the same if no other correct wording exists.
            When the source questions or the materials already name a term, a person, a notation, a command, or a menu item, use that name with the same spelling.
            Do not invent facts the source questions or the materials contradict.
            Each question stands alone. Write any program, table, figure text, or dialogue in the prompt itself.
            Do not refer to the textbook, a lesson, a chapter, or "the materials".
            Cover the same parts of the topic. Do not make the variant easier or harder than the source.
            Write in the same language as the source questions.
            A prompt that only rewords the source is not a variant. Change the situation, the values, or what is being asked about.
            Two variant questions must not test the same fact.

            Sources of truth, in this order:
            1. The source questions. Their terms, notation, and facts are correct by definition.
            2. The materials, when they cover the point.
            3. Nothing else. Do not bring in terms, commands, or facts that neither the source quiz nor the materials contain.

            When the rules conflict, keep this priority:
            1. Every answer is correct and matches the source and the materials.
            2. The question tests the same skill at the same difficulty.
            3. The answer differs from the source.
            Never make an answer wrong, or mark a true option false, just to make it differ.

            When the topic offers little to vary:
            - Computed or scenario answers: change the input values, names, or situation; that is always possible.
            - Fixed-term answers: ask about a sibling term of the same kind that the source quiz or the materials name (another command, another menu item, another part of the same structure), or keep the term and rewrite the stem.
            - multiple-choice: swap in a different true item of the same category, or turn a correct option into a nearby mistake and a distractor into a true fact; both must stay true or false as marked.
            - matching: when the topic or materials name more terms of the same kind, replace at least one term; otherwise keep the terms and reword each meaning so it stays accurate.
            - order: a parallel procedure is best; rewording the same procedure's steps is acceptable when no other procedure exists.

            JSON shape:
            {{jsonShape}}

            {{GeneratedQuizWritingRules.SharedStyle}}
            {{GeneratedQuizWritingRules.OrderAndMatchingStyle}}

            Rules:
            - Return exactly the requested number of questions, in the same order as the source list.
            - Use the same type string on each question as in the source list.
            - Do not include a points field; points are copied from the source.
            - Every non-matching prompt must differ from the source prompt. Matching may keep the same stem when the pairs differ.
            - open-text: a computed value must differ from the source; a fixed lesson term may stay the same when the stem is rewritten.
            - open-text with openTextRule in the source: keep the same kind of answer, because the source rule is copied onto the variant and you do not need to repeat it. "numeric" needs one bare number on a similar scale; "program-output" needs the exact printed text, with its line breaks and spacing; "caseSensitive" text keeps the exact letter case.
            - multiple-choice: the set of correct option texts must differ from the source, without making any option wrong.
            - order: the steps must differ from the source; rewording the same procedure is acceptable when no other procedure exists.
            - matching: the term/meaning pairs must differ from the source; replace at least one term when the topic allows, otherwise reword meanings accurately.
            - single-choice: prefer a different correct option text; a fixed lesson term may stay the same when the stem and wrong choices are rewritten.
            {{GeneratedQuizWritingRules.TypeConstraints}}
            - title and every prompt must be non-empty.{{teacherBlock}}
            """;
    }

    internal static string BuildUserPrompt(
        string sourceTitle,
        IReadOnlyList<(int Index, QuestionContent Question)> textSlots,
        bool hasMaterials)
    {
        var materials = hasMaterials
            ? """

              Materials folder: available via list_files, grep, and read_file. Keep terms and notation from those files.
              """
            : string.Empty;

        var builder = new StringBuilder();
        builder.Append("Source title: ").Append(sourceTitle.Trim()).AppendLine();
        builder.Append("Number of questions to rewrite: ")
            .Append(textSlots.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .AppendLine();
        builder.Append(materials);
        builder.AppendLine();
        builder.AppendLine("Rewrite each question below into a parallel item. Keep type and skill. Change numbers, names, and situation so the answer differs.");
        builder.AppendLine("Source questions (JSON array; reply with a quiz object whose questions array matches this length and order):");
        builder.AppendLine(SerializeSourceQuestions(textSlots));
        return builder.ToString().TrimEnd();
    }

    private static string SerializeSourceQuestions(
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

    private static bool AcceptOrderRewrite(
        QuestionContent?[] sources,
        int index,
        QuestionContent candidate)
    {
        if ((uint)index >= (uint)sources.Length || sources[index] is not { } source)
        {
            return true;
        }

        if (string.Equals(source.Prompt.Trim(), candidate.Prompt.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        var sourceSteps = source.Choices.Select(choice => choice.Text.Trim());
        var candidateSteps = candidate.Choices.Select(choice => choice.Text.Trim());
        return !sourceSteps.SequenceEqual(candidateSteps, StringComparer.OrdinalIgnoreCase);
    }

    private static void EnsurePromptDiffers(QuestionContent source, QuestionContent variant, int index)
    {
        if (string.Equals(source.Prompt.Trim(), variant.Prompt.Trim(), StringComparison.Ordinal))
        {
            throw new QuizGenerationException(
                $"У вопроса {index + 1} формулировка совпадает с исходной. Измените ситуацию или числа.");
        }
    }

    private static void EnsureAnswerDiffers(QuestionContent source, QuestionContent variant, int index)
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
                var sourceSteps = source.Choices.Select(choice => choice.Text.Trim()).ToList();
                var variantSteps = variant.Choices.Select(choice => choice.Text.Trim()).ToList();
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

    private static OpenTextRule? PreserveOpenTextRule(QuestionContent source)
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

    private static (int Lines, int Chars) ProgramOutputLimits(QuestionContent source)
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
