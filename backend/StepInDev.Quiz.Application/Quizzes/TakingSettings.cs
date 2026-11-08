using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record TakingSettings(bool Practice, int? TimeLimitMinutes)
{
    public bool CollectStudentInfo => !Practice;

    public bool ForwardOnly => !Practice;

    public static TakingSettings Resolve(QuizAggregate quiz)
    {
        ArgumentNullException.ThrowIfNull(quiz);

        if (quiz.Mode == QuizMode.Practice)
        {
            return new TakingSettings(Practice: true, TimeLimitMinutes: null);
        }

        return new TakingSettings(Practice: false, quiz.TimeLimitMinutes);
    }
}
