using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static class QuizDraftReadiness
{
    public static IReadOnlyList<QuizIssue> Evaluate(QuizDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(draft.Questions);

        var questions = draft.Questions
            .Select(question => Question.Create(
                question.Id,
                question.Prompt,
                question.Type,
                question.AcceptedAnswer,
                question.Choices
                    .Select(choice => Choice.Create(choice.Id, choice.Text, choice.IsCorrect, choice.Match))
                    .ToList(),
                question.Points))
            .ToList();

        return QuizReadiness.Evaluate(questions);
    }

    public static bool IsReady(QuizDraft draft) => Evaluate(draft).Count == 0;
}
