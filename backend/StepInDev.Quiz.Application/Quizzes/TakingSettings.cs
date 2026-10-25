using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record TakingSettings(
    bool CollectStudentInfo,
    int? TimeLimitMinutes = null,
    bool ForwardOnly = false)
{
    public static TakingSettings Resolve(QuizAggregate quiz, TakingPreferences global)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        ArgumentNullException.ThrowIfNull(global);

        var normalized = global.Normalized();
        if (quiz.OverrideTakingSettings)
        {
            return new TakingSettings(
                quiz.CollectStudentInfo,
                quiz.TimeLimitMinutes,
                normalized.ForwardOnly);
        }

        return new TakingSettings(
            normalized.CollectStudentInfo,
            normalized.TimeLimitMinutes,
            normalized.ForwardOnly);
    }
}
