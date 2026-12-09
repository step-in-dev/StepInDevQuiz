using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static class QuizContentReadiness
{
    public static IReadOnlyList<QuizIssue> Evaluate(QuizContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(content.Questions);

        var questions = content.Questions
            .Select(question => Question.Create(
                question.Id,
                question.Prompt,
                question.Type,
                question.AcceptedAnswer,
                question.Choices
                    .Select(choice => Choice.Create(choice.Id, choice.Text, choice.IsCorrect, choice.Match))
                    .ToList(),
                new QuestionOptions(
                    question.Points,
                    question.ImageId,
                    question.OpenTextRule)))
            .ToList();

        return QuizReadiness.Evaluate(questions);
    }

    public static bool IsReady(QuizContent content) => Evaluate(content).Count == 0;
}
