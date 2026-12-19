using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

/// <summary>
/// One draft slot during generation: either a valid <see cref="QuestionContent"/> or the raw
/// draft that failed per-question validation (routed to the auditor with its validation error).
/// </summary>
internal sealed record QuizAuditDraftSlot(
    QuestionContent? Question,
    GeneratedQuestionDocument? RawDraft,
    QuestionType? TargetType,
    int Points,
    string? ValidationError,
    bool IsLongOpenTextFailure,
    bool IsPreservedImage);

internal sealed record QuizAuditDraft(string Title, IReadOnlyList<QuizAuditDraftSlot> Slots);

internal static partial class GeneratedQuizDraftParser
{
    internal const string EmptyQuizDraftMessage = "В сгенерированном тесте должен быть хотя бы один вопрос.";
    internal const string EmptyAdditionalQuestionsMessage = "В ответе модели должен быть хотя бы один вопрос.";

    internal static QuizAuditDraft ParseQuizDraft(string? content, int questionCount, bool assignPoints)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        var document = GeneratedQuizParser.DeserializeDocument(content);
        var title = document.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            throw new QuizGenerationException("У сгенерированного теста нет названия.");
        }

        if (document.Questions is null || document.Questions.Count == 0)
        {
            throw new QuizGenerationException(EmptyQuizDraftMessage);
        }

        var slots = ParseSlots(document.Questions, questionCount, assignPoints, EmptyQuizDraftMessage);
        return new QuizAuditDraft(title, slots);
    }

    internal static QuizAuditDraft ParseAdditionalQuestionsDraft(
        string? content,
        int questionCount,
        bool assignPoints)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        var document = GeneratedQuizParser.DeserializeDocument(content);
        if (document.Questions is null || document.Questions.Count == 0)
        {
            throw new QuizGenerationException(EmptyAdditionalQuestionsMessage);
        }

        var slots = ParseSlots(document.Questions, questionCount, assignPoints, EmptyAdditionalQuestionsMessage);
        return new QuizAuditDraft(string.Empty, slots);
    }

    internal static QuizAuditDraft ParseVariantDraft(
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

        var slots = new QuizAuditDraftSlot?[source.Questions.Count];
        foreach (var (index, question) in imageSlots)
        {
            slots[index] = new QuizAuditDraftSlot(
                Question: GeneratedQuizParser.CloneWithNewIds(question),
                RawDraft: null,
                TargetType: question.Type,
                Points: question.Points,
                ValidationError: null,
                IsLongOpenTextFailure: false,
                IsPreservedImage: true);
        }

        for (var i = 0; i < textSlots.Count; i++)
        {
            var (sourceIndex, sourceQuestion) = textSlots[i];
            // Pass sourceIndex (not the text-slot position i) so validation-error
            // numbering matches audit numbers, which use the slot position.
            slots[sourceIndex] = ParseVariantSlot(document.Questions[i], sourceIndex, sourceQuestion);
        }

        var result = new List<QuizAuditDraftSlot>(slots.Length);
        for (var index = 0; index < slots.Length; index++)
        {
            result.Add(slots[index]
                ?? throw new QuizGenerationException($"Не удалось собрать вопрос {index + 1}."));
        }

        return new QuizAuditDraft(title, result);
    }

    internal static QuizAuditRequestItem ToRequestItem(
        int number,
        QuizAuditDraftSlot slot,
        QuestionContent? source)
    {
        return slot.Question is { } question
            ? ToValidRequestItem(number, slot, question, source)
            : ToInvalidRequestItem(number, slot, source);
    }

    private static List<QuizAuditDraftSlot> ParseSlots(
        List<GeneratedQuestionDocument> questions,
        int questionCount,
        bool assignPoints,
        string emptyFallback)
    {
        var take = Math.Min(questions.Count, questionCount);
        var slots = new List<QuizAuditDraftSlot>(take);
        for (var index = 0; index < take; index++)
        {
            slots.Add(ParseQuizSlot(questions[index], index, assignPoints));
        }

        // No slot has a known target type (every item is null or an unrecognized
        // type): the auditor has no schema to repair against, so treat this as a
        // document-level failure and let CompleteWithRepairAsync regenerate.
        if (slots.Count > 0 && slots.All(slot => slot.TargetType is null))
        {
            var firstError = slots
                .Select(slot => slot.ValidationError)
                .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
            throw new QuizGenerationException(firstError ?? emptyFallback);
        }

        return slots;
    }

    private static QuizAuditDraftSlot ParseQuizSlot(
        GeneratedQuestionDocument? raw,
        int index,
        bool assignPoints)
    {
        var points = assignPoints
            ? GeneratedQuizParser.ClampPoints(raw?.Points)
            : QuizLimits.DefaultQuestionPoints;
        if (raw is null)
        {
            return InvalidSlot(
                raw: null,
                targetType: null,
                points,
                $"У вопроса {index + 1} нет формулировки.",
                isLongOpenTextFailure: false);
        }

        try
        {
            var parsed = GeneratedQuizParser.ToQuestion(
                raw,
                index,
                assignPoints,
                dropLongOpenText: false)
                ?? throw new QuizGenerationException(
                    $"У вопроса {index + 1} верный ответ должен содержать не больше двух токенов.");

            return new QuizAuditDraftSlot(
                Question: parsed,
                RawDraft: null,
                TargetType: parsed.Type,
                Points: parsed.Points,
                ValidationError: null,
                IsLongOpenTextFailure: false,
                IsPreservedImage: false);
        }
        catch (QuizGenerationException ex)
        {
            return InvalidSlot(
                raw,
                TryTargetType(raw),
                points,
                ex.Message,
                GeneratedOpenTextParser.IsLongOpenTextError(ex.Message));
        }
    }

    private static QuizAuditDraftSlot ParseVariantSlot(
        GeneratedQuestionDocument? raw,
        int index,
        QuestionContent sourceQuestion)
    {
        if (raw is null)
        {
            return InvalidSlot(
                raw: null,
                targetType: sourceQuestion.Type,
                sourceQuestion.Points,
                $"У вопроса {index + 1} нет формулировки.",
                isLongOpenTextFailure: false);
        }

        if (!GeneratedQuizParser.TryParseQuestionType(raw.Type, out var parsedType)
            || parsedType != sourceQuestion.Type)
        {
            return InvalidSlot(
                raw,
                sourceQuestion.Type,
                sourceQuestion.Points,
                $"У вопроса {index + 1} тип должен остаться «{GeneratedQuizParser.ToJsonTypeName(sourceQuestion.Type)}».",
                isLongOpenTextFailure: false);
        }

        try
        {
            var enforcedRule = QuizVariantService.PreserveOpenTextRule(sourceQuestion);
            var (maxOutputLines, maxOutputChars) = QuizVariantService.ProgramOutputLimits(sourceQuestion);
            var parsed = GeneratedQuizParser.ToQuestion(
                raw,
                index,
                assignPoints: true,
                dropLongOpenText: false,
                enforcedOpenTextRule: enforcedRule ?? new OpenTextRule(),
                maxProgramOutputLines: maxOutputLines,
                maxProgramOutputChars: maxOutputChars)
                ?? throw new QuizGenerationException($"У вопроса {index + 1} нет формулировки.");

            if (sourceQuestion.Type != QuestionType.Matching)
            {
                QuizVariantService.EnsurePromptDiffers(sourceQuestion, parsed, index);
            }

            QuizVariantService.EnsureAnswerDiffers(sourceQuestion, parsed, index);
            var valid = parsed with
            {
                Points = sourceQuestion.Points,
                OpenTextRule = enforcedRule
            };
            return new QuizAuditDraftSlot(
                Question: valid,
                RawDraft: null,
                TargetType: sourceQuestion.Type,
                Points: sourceQuestion.Points,
                ValidationError: null,
                IsLongOpenTextFailure: false,
                IsPreservedImage: false);
        }
        catch (QuizGenerationException ex)
        {
            return InvalidSlot(
                raw,
                sourceQuestion.Type,
                sourceQuestion.Points,
                ex.Message,
                GeneratedOpenTextParser.IsLongOpenTextError(ex.Message));
        }
    }

    private static QuizAuditDraftSlot InvalidSlot(
        GeneratedQuestionDocument? raw,
        QuestionType? targetType,
        int points,
        string validationError,
        bool isLongOpenTextFailure) =>
        new(
            Question: null,
            RawDraft: raw,
            TargetType: targetType,
            Points: points,
            ValidationError: validationError,
            IsLongOpenTextFailure: isLongOpenTextFailure,
            IsPreservedImage: false);

    private static QuestionType? TryTargetType(GeneratedQuestionDocument raw) =>
        GeneratedQuizParser.TryParseQuestionType(raw.Type, out var parsed) ? parsed : null;

    private static QuizAuditRequestItem ToValidRequestItem(
        int number,
        QuizAuditDraftSlot slot,
        QuestionContent question,
        QuestionContent? source)
    {
        var isOpenText = question.Type == QuestionType.OpenText;
        return new QuizAuditRequestItem(
            number,
            GeneratedQuizParser.ToJsonTypeName(question.Type),
            question.Prompt,
            isOpenText ? question.AcceptedAnswer : null,
            ToOpenTextRulePayload(question),
            ToChoicePayloads(question),
            source is null ? null : ToSourcePayload(source),
            slot.ValidationError)
        {
            Warnings = QuizAuditDraftHints.Collect(question, source)
        };
    }

    private static QuizAuditRequestItem ToInvalidRequestItem(
        int number,
        QuizAuditDraftSlot slot,
        QuestionContent? source)
    {
        var targetType = slot.TargetType;
        var typeName = targetType is { } type
            ? GeneratedQuizParser.ToJsonTypeName(type)
            : slot.RawDraft?.Type?.Trim() ?? string.Empty;
        var isOpenText = targetType == QuestionType.OpenText;
        return new QuizAuditRequestItem(
            number,
            typeName,
            slot.RawDraft?.Prompt?.Trim() ?? string.Empty,
            isOpenText ? slot.RawDraft?.AcceptedAnswer : null,
            isOpenText ? ToRawOpenTextRulePayload(slot.RawDraft, source) : null,
            isOpenText ? null : ToRawChoicePayloads(slot.RawDraft, targetType),
            source is null ? null : ToSourcePayload(source),
            slot.ValidationError);
    }

    private static QuizAuditOpenTextRulePayload? ToOpenTextRulePayload(QuestionContent question)
    {
        return question.Type != QuestionType.OpenText
            ? null
            : ToRulePayload(question.OpenTextRule);
    }

    private static QuizAuditOpenTextRulePayload? ToRawOpenTextRulePayload(
        GeneratedQuestionDocument? raw,
        QuestionContent? source)
    {
        var rule = source is not null
            ? QuizVariantService.PreserveOpenTextRule(source)
            : GeneratedOpenTextParser.TryParseRuleForDraft(raw?.OpenTextRule);
        return ToRulePayload(rule);
    }

    private static QuizAuditOpenTextRulePayload? ToRulePayload(OpenTextRule? rule)
    {
        var normalized = rule?.NormalizeForStorage();
        if (normalized is null)
        {
            return null;
        }

        bool? caseSensitive = normalized.CaseSensitive ? true : null;
        bool? ignoreWhitespace = normalized.IgnoreWhitespace ? true : null;
        return new QuizAuditOpenTextRulePayload(
            GeneratedOpenTextParser.ToJsonModeName(normalized.Mode),
            caseSensitive,
            ignoreWhitespace,
            normalized.NumericTolerance,
            normalized.AdditionalAcceptedAnswers);
    }

    private static QuizAuditSourcePayload ToSourcePayload(QuestionContent source) =>
        new(
            source.Prompt,
            source.Type == QuestionType.OpenText ? source.AcceptedAnswer : null,
            ToChoicePayloads(source));

    private static List<QuizAuditChoicePayload>? ToChoicePayloads(QuestionContent question)
    {
        return question.Type switch
        {
            QuestionType.OpenText => null,
            QuestionType.Order => question.Choices
                .Select(choice => new QuizAuditChoicePayload(choice.Text))
                .ToList(),
            QuestionType.Matching => question.Choices
                .Select(choice => new QuizAuditChoicePayload(choice.Text, Match: choice.Match))
                .ToList(),
            _ => question.Choices
                .Select(choice => new QuizAuditChoicePayload(choice.Text, IsCorrect: choice.IsCorrect))
                .ToList()
        };
    }

    private static List<QuizAuditChoicePayload>? ToRawChoicePayloads(
        GeneratedQuestionDocument? raw,
        QuestionType? targetType)
    {
        if (raw?.Choices is null)
        {
            return null;
        }

        var result = new List<QuizAuditChoicePayload>(raw.Choices.Count);
        foreach (var choice in raw.Choices)
        {
            if (choice is null)
            {
                // Keep a placeholder so payload indices stay aligned with the
                // validation error (e.g. "У варианта 1 ... нет текста.").
                result.Add(new QuizAuditChoicePayload(
                    string.Empty,
                    Match: targetType == QuestionType.Matching ? string.Empty : null,
                    IsCorrect: targetType is QuestionType.Order or QuestionType.Matching
                        ? null
                        : false));
                continue;
            }

            result.Add(new QuizAuditChoicePayload(
                targetType == QuestionType.Order
                    ? OrderStepIndentation.NormalizeSingleStep(choice.Text)
                    : choice.Text?.Trim() ?? string.Empty,
                Match: targetType == QuestionType.Matching ? choice.Match?.Trim() : null,
                IsCorrect: targetType is QuestionType.Order or QuestionType.Matching
                    ? null
                    : choice.IsCorrect));
        }

        return result;
    }
}
