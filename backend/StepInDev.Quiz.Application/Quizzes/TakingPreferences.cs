using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record TakingPreferences(
    bool CollectStudentInfo,
    int? TimeLimitMinutes = null,
    bool ForwardOnly = true)
{
    public const bool DefaultCollectStudentInfo = true;

    public const bool DefaultForwardOnly = true;

    public static TakingPreferences Empty { get; } =
        new(DefaultCollectStudentInfo, QuizLimits.DefaultTimeLimitMinutes, DefaultForwardOnly);

    public TakingPreferences Normalized() =>
        new(CollectStudentInfo, NormalizeTimeLimit(TimeLimitMinutes), ForwardOnly);

    internal static int? NormalizeTimeLimit(int? timeLimitMinutes)
    {
        if (timeLimitMinutes is null)
        {
            return null;
        }

        var minutes = timeLimitMinutes.Value;
        if (minutes is < QuizLimits.MinTimeLimitMinutes or > QuizLimits.MaxTimeLimitMinutes)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        return minutes;
    }
}
