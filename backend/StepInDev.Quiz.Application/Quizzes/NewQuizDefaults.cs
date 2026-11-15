using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record NewQuizDefaults(
    QuizMode Mode,
    int TimeLimitMinutes,
    QuestionShuffle QuestionShuffle = QuestionShuffle.All)
{
    public static NewQuizDefaults Empty { get; } =
        new(QuizMode.Control, QuizLimits.DefaultTimeLimitMinutes, QuestionShuffle.All);

    public NewQuizDefaults Normalized()
    {
        var mode = Enum.IsDefined(Mode) ? Mode : QuizMode.Control;
        var questionShuffle = Enum.IsDefined(QuestionShuffle) ? QuestionShuffle : QuestionShuffle.All;
        return new(mode, NormalizeTimeLimit(TimeLimitMinutes), questionShuffle);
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
