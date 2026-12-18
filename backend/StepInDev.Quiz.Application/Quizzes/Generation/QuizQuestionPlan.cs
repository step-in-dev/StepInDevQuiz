namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizQuestionPlan
{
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

    internal static QuizGenerationQuestionTypes TypesAnnouncedInUserPrompt(
        QuizGenerationQuestionTypes selectedTypes,
        QuizGenerationQuestionTypes alreadyPresentOnceTypes)
    {
        if (alreadyPresentOnceTypes.HasFlag(QuizGenerationQuestionTypes.Matching)
            && selectedTypes != QuizGenerationQuestionTypes.Matching)
        {
            return selectedTypes & ~QuizGenerationQuestionTypes.Matching;
        }

        return selectedTypes;
    }

    internal static string BuildQuestionPlan(
        int questionCount,
        QuizGenerationQuestionTypes questionTypes,
        QuizGenerationQuestionTypes alreadyPresentOnceTypes = QuizGenerationQuestionTypes.None,
        QuizGenerationDifficulty difficulty = QuizGenerationDifficulty.OnLevel,
        bool assignPoints = false,
        bool includeType = true)
    {
        var slots = AssignQuestionPlan(questionCount, questionTypes, alreadyPresentOnceTypes);
        var lines = new string[slots.Count];
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            var line = includeType
                ? $"{index + 1}. {slot.Form}, {slot.Type}"
                : $"{index + 1}. {slot.Form}";
            if (assignPoints)
            {
                line += $", {GeneratedQuestionPointsRubric.FormatPlanTarget(TargetTier(slot.Form, difficulty))}";
            }

            lines[index] = line;
        }

        return string.Join('\n', lines);
    }

    private static GeneratedQuestionPointsTier TargetTier(string form, QuizGenerationDifficulty difficulty)
    {
        return form switch
        {
            "Matching" or "Define" => GeneratedQuestionPointsTier.Recall,
            "Fill the gap" => difficulty == QuizGenerationDifficulty.Challenge
                ? GeneratedQuestionPointsTier.Apply
                : GeneratedQuestionPointsTier.Recall,
            "Next step" or "Apply" => difficulty == QuizGenerationDifficulty.Easy
                ? GeneratedQuestionPointsTier.Recall
                : GeneratedQuestionPointsTier.Apply,
            "Predict" or "Order" or "Diagnose" => difficulty == QuizGenerationDifficulty.Challenge
                ? GeneratedQuestionPointsTier.MultiStep
                : GeneratedQuestionPointsTier.Apply,
            "Disagree" => difficulty == QuizGenerationDifficulty.Easy
                ? GeneratedQuestionPointsTier.Apply
                : GeneratedQuestionPointsTier.MultiStep,
            "Choose the one that works" or "What changed" => difficulty switch
            {
                QuizGenerationDifficulty.Easy => GeneratedQuestionPointsTier.Apply,
                QuizGenerationDifficulty.Challenge => GeneratedQuestionPointsTier.Complex,
                _ => GeneratedQuestionPointsTier.MultiStep
            },
            _ => throw new ArgumentOutOfRangeException(nameof(form), form, null)
        };
    }

    private static List<QuestionPlanSlot> AssignQuestionPlan(
        int questionCount,
        QuizGenerationQuestionTypes questionTypes,
        QuizGenerationQuestionTypes alreadyPresentOnceTypes)
    {
        var usable = new List<QuestionPlanSlot>(QuestionForms.Length);
        var repeatable = new List<QuestionPlanSlot>(QuestionForms.Length);
        foreach (var form in QuestionForms)
        {
            if (ShouldSkipForm(form, questionTypes, alreadyPresentOnceTypes))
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

        if (usable.Count == 0)
        {
            return [];
        }

        if (repeatable.Count == 0)
        {
            repeatable.AddRange(usable);
        }

        return FillSlots(questionCount, usable, repeatable);
    }

    private static bool ShouldSkipForm(
        QuestionFormSpec form,
        QuizGenerationQuestionTypes questionTypes,
        QuizGenerationQuestionTypes alreadyPresentOnceTypes)
    {
        if (form.OmitWhen != QuizGenerationQuestionTypes.None
            && questionTypes.HasFlag(form.OmitWhen))
        {
            return true;
        }

        return form.PreferredTypes is [QuizGenerationQuestionTypes.Matching]
            && alreadyPresentOnceTypes.HasFlag(QuizGenerationQuestionTypes.Matching)
            && questionTypes != QuizGenerationQuestionTypes.Matching;
    }

    private static List<QuestionPlanSlot> FillSlots(
        int questionCount,
        List<QuestionPlanSlot> usable,
        List<QuestionPlanSlot> repeatable)
    {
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

    private readonly record struct QuestionFormSpec(
        string Name,
        QuizGenerationQuestionTypes[] PreferredTypes,
        bool Once,
        QuizGenerationQuestionTypes OmitWhen = QuizGenerationQuestionTypes.None);

    private readonly record struct QuestionPlanSlot(string Form, string Type);
}
