namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizGenerationPromptRules
{
    public static string FormatShardDraftHeader(QuizGenerationUserPromptSpec spec) =>
        FormatRulesHeader(
            spec,
            materials: string.Empty,
            $"Total quiz size: {spec.QuestionCount} questions (write only your assigned subset below).",
            shardAssignment: true);

    public static string FormatUnshardedHeader(
        QuizGenerationUserPromptSpec spec,
        string materials,
        string countLine) =>
        FormatRulesHeader(spec, materials, countLine, shardAssignment: false);

    internal static string FormatDifficultyBlock(
        QuizGenerationDifficulty difficulty,
        bool assignPoints,
        bool shardAssignment = false,
        string? followInstruction = null)
    {
        var profile = Profile(difficulty, shardAssignment, followInstruction);
        var pointsTarget = assignPoints
            ? $"\n- {profile.PointsTarget}"
            : string.Empty;
        return $"""
            Difficulty: {QuizGenerationService.DifficultyLabel(difficulty)}
            - {profile.Instruction}
            - {profile.SizeRule}
            - {profile.EdgeRule}{pointsTarget}
            """;
    }

    private static string FormatRulesHeader(
        QuizGenerationUserPromptSpec spec,
        string materials,
        string countLine,
        bool shardAssignment) =>
        $"""
            {FormatDifficultyBlock(spec.Difficulty, spec.AssignPoints, shardAssignment)}
            Question types: {QuizGenerationService.QuestionTypesLabel(spec.QuestionTypes)}
            - {QuestionTypesInstruction(spec.QuestionTypes, shardAssignment)}
            {countLine}
            {materials}
            """;

    private static DifficultyProfile Profile(
        QuizGenerationDifficulty difficulty,
        bool shardAssignment,
        string? followInstruction = null)
    {
        var follow = followInstruction
            ?? (shardAssignment ? "Follow the Full quiz blueprint." : "Follow the question plan.");
        return difficulty switch
        {
            QuizGenerationDifficulty.Easy => new DifficultyProfile(
                Instruction:
                $"Easy — one rule or one fact per item, at most a 1–2 step trace. Wrong choices are common beginner slips. Order questions use 3 steps and matching questions 3–4 pairs. {follow} Easy is the demand, not the job.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to at most 3 lines, with no nesting.",
                EdgeRule:
                "Do not use edge cases (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Target tiers: 1 (recall) and 2 (apply) only; keep every question within 1–2 points."),
            QuizGenerationDifficulty.Challenge => new DifficultyProfile(
                Instruction:
                $"Challenge — stretch items that are still solvable in class, not university-level: trace 3 or more steps, or a loop or condition that changes state. Wrong choices are subtle misconceptions, such as off-by-one errors or `<` vs `<=`. What changed hinges on a one-character change. Order questions use 4–5 steps (never repeat or pad steps just to reach 5) and matching questions 5–6 pairs (never pad with extra terms or tautologies just to reach 5–6). {follow} Challenge is the demand, not the job.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to at most 8 lines. One nested loop or condition is allowed.",
                EdgeRule:
                "Up to about a third of the questions may use a fair edge the lesson covers (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Target tiers: 2 (apply), 3 (multi-step), and 4 (complex) for multi-branch or nested work; keep recall slots (Matching or Define) at 1."),
            _ => new DifficultyProfile(
                Instruction:
                $"On-level — classroom-typical demand, not easier and not a stretch. {follow} A lesson check is a spread of jobs, not copies of working out a result: one short recall (Matching or Define), several applications of the taught skill, one mistake to find (Diagnose), and one transfer to a new situation (Apply). Difficulty does not change those jobs.",
                SizeRule:
                "Keep a program, a calculation, or a quoted passage to a few simple lines.",
                EdgeRule:
                "At most one question may use a fair edge the lesson covers (empty input, zero, an empty selection, undo after two steps).",
                PointsTarget:
                "Target tiers: 1 (recall), 2 (apply), and 3 (multi-step); do not use 4 on On-level.")
        };
    }

    private static string QuestionTypesInstruction(QuizGenerationQuestionTypes questionTypes, bool shardAssignment)
    {
        var names = TypeJsonNames(questionTypes);
        var quoted = FormatQuotedTypeNames(names);
        if (names.Count == 1 || shardAssignment)
        {
            return $"Use only {quoted} questions. Do not include other question types.";
        }

        return $"Use only {quoted} questions. Do not include other question types. When the requested question count is greater than 1, do not use only one of them.";
    }

    internal static List<string> TypeJsonNames(QuizGenerationQuestionTypes questionTypes)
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

    private readonly record struct DifficultyProfile(
        string Instruction,
        string SizeRule,
        string EdgeRule,
        string PointsTarget);
}
