using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record TakingSettings(bool CollectStudentInfo)
{
    public static TakingSettings Resolve(QuizAggregate quiz, TakingPreferences global)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        ArgumentNullException.ThrowIfNull(global);

        if (quiz.OverrideTakingSettings)
        {
            return new TakingSettings(quiz.CollectStudentInfo);
        }

        return new TakingSettings(global.CollectStudentInfo);
    }
}
