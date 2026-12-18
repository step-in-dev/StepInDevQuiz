using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static class SubmittedAnswerRules
{
    public static bool HasReceivedAnswer(QuizSnapshotQuestion question, SubmittedAnswer? answer)
    {
        ArgumentNullException.ThrowIfNull(question);

        if (answer is null)
        {
            return false;
        }

        if (question.Type == QuestionType.OpenText)
        {
            return !string.IsNullOrWhiteSpace(answer.Text);
        }

        return answer.ChoiceIds is { Count: > 0 }
            && answer.ChoiceIds.Any(id => id != Guid.Empty);
    }
}
