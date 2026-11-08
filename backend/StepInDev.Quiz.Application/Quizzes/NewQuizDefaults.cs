using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record NewQuizDefaults(QuizMode Mode, int TimeLimitMinutes)
{
    public static NewQuizDefaults Empty { get; } =
        new(QuizMode.Control, QuizLimits.DefaultTimeLimitMinutes);

    public NewQuizDefaults Normalized()
    {
        var mode = Enum.IsDefined(Mode) ? Mode : QuizMode.Control;
        return new(mode, NormalizeTimeLimit(TimeLimitMinutes));
    }

    internal static int NormalizeTimeLimit(int timeLimitMinutes)
    {
        if (timeLimitMinutes is < QuizLimits.MinTimeLimitMinutes or > QuizLimits.MaxTimeLimitMinutes)
        {
            return QuizLimits.DefaultTimeLimitMinutes;
        }

        return timeLimitMinutes;
    }
}
