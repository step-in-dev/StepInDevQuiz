using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record TakingPreferences(bool CollectStudentInfo, int? TimeLimitMinutes = null)
{
    public const bool DefaultCollectStudentInfo = false;

    public static TakingPreferences Empty { get; } = new(DefaultCollectStudentInfo);

    public TakingPreferences Normalized() =>
        new(CollectStudentInfo, NormalizeTimeLimit(TimeLimitMinutes));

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
