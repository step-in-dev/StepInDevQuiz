using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal enum GeneratedQuestionPointsTier
{
    Recall = 1,
    Apply = 2,
    MultiStep = 3,
    Complex = 4
}

internal static class GeneratedQuestionPointsRubric
{
    public const string GeneratorPointsAudience = """
        - points: integer from 1 to 4 for each question, chosen from four qualitative effort tiers based on the actual work the student must perform — not on prompt length or surface framing:
          - 1 (recall): direct recall, definition, matching terms to meanings, or recognizing one rule or syntax fact without intermediate steps — even if framed as a story, a dialogue, or a short snippet answerable from one rule without tracing.
          - 2 (apply): one concrete linear task — a short calculation or 1–2 step linear trace, spotting one clear mistake in a short sequence, choosing the next step, filling one gap by applying a rule, or ordering a short sequence.
          - 3 (multi-step): compound work — checking every option independently against a rule or target result (such as multiple-choice where each option must be verified), comparing two versions or claims by working through both, tracing a loop or branching condition that changes state, or handling an edge case.
          - 4 (complex, Challenge only): tracing or comparing multiple multi-step programs or branches, or a nested loop/condition with state changes and an edge case.
          A code listing or a two-student dialogue does not raise points if the student can answer from one rule without tracing. Questions of equivalent student effort must receive the same points; do not inflate or jitter points just to create variety. When a question is borderline between two tiers, use the lower tier. Follow each question plan slot's target tier when writing the item, and match points to the question actually written.
        """;

    public const string GeneratorPointsRule =
        "- points: required integer from 1 to 4 on every question, after choices, acceptedAnswer, or openTextRule.";

    public const string AuditorCalibrationChecklist =
        "- Points tier calibration (all types): After checking and rewriting, classify every question's actual student effort side-by-side into one tier: \"recall\" (1 pt: direct recall, definition, matching, or one rule with no tracing), \"apply\" (2 pts: one linear task — short calculation/trace, one clear bug, next step, one-rule gap, or short order), \"multi-step\" (3 pts: checking multiple options independently, comparing two versions/claims, tracing a loop/branch that changes state, or an edge case), or \"complex\" (4 pts, Challenge only: multiple multi-step branches/programs or nested state-changing logic). Equivalent effort MUST get the same tier; do not vary tiers artificially. When borderline, pick the lower tier.";

    public static string TierJsonName(GeneratedQuestionPointsTier tier) =>
        tier switch
        {
            GeneratedQuestionPointsTier.Recall => "recall",
            GeneratedQuestionPointsTier.Apply => "apply",
            GeneratedQuestionPointsTier.MultiStep => "multi-step",
            GeneratedQuestionPointsTier.Complex => "complex",
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };

    public static string FormatPlanTarget(GeneratedQuestionPointsTier tier)
    {
        var points = (int)tier;
        var unit = points == 1 ? "pt" : "pts";
        return $"target: {TierJsonName(tier)} ({points} {unit})";
    }

    public static string AuditorDifficultyConstraint(QuizGenerationDifficulty? difficulty) =>
        difficulty switch
        {
            QuizGenerationDifficulty.Easy =>
                "Difficulty: Easy — classify every item using \"recall\" or \"apply\" only.",
            QuizGenerationDifficulty.Challenge =>
                "Difficulty: Challenge — classify every item using \"recall\", \"apply\", \"multi-step\", or \"complex\".",
            _ =>
                "Difficulty: On-level — classify every item using \"recall\", \"apply\", or \"multi-step\" only (do not use \"complex\")."
        };

    public static bool TryParseTier(string? value, out GeneratedQuestionPointsTier tier)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "recall":
                tier = GeneratedQuestionPointsTier.Recall;
                return true;
            case "apply":
                tier = GeneratedQuestionPointsTier.Apply;
                return true;
            case "multi-step" or "multistep" or "multi_step":
                tier = GeneratedQuestionPointsTier.MultiStep;
                return true;
            case "complex":
                tier = GeneratedQuestionPointsTier.Complex;
                return true;
            default:
                tier = default;
                return false;
        }
    }

    public static int? TryResolvePoints(
        string? rawTier,
        QuestionContent question,
        QuizGenerationDifficulty? difficulty)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (!TryParseTier(rawTier, out var tier))
        {
            return null;
        }

        return ApplyGuardrails((int)tier, question, difficulty);
    }

    public static int ApplyGuardrails(
        int points,
        QuestionContent question,
        QuizGenerationDifficulty? difficulty)
    {
        ArgumentNullException.ThrowIfNull(question);
        var maxPoints = difficulty switch
        {
            QuizGenerationDifficulty.Easy => 2,
            QuizGenerationDifficulty.Challenge => 4,
            _ => 3
        };
        points = Math.Min(points, maxPoints);
        points = ApplyQuestionTypeGuardrails(points, question);
        return QuizLimits.NormalizeQuestionPoints(points);
    }

    private static int ApplyQuestionTypeGuardrails(int points, QuestionContent question)
    {
        if (question.Type == QuestionType.MultipleChoice
            && question.Choices.Count(choice => choice.IsCorrect) >= 2)
        {
            return Math.Max(points, 2);
        }

        return points;
    }
}
