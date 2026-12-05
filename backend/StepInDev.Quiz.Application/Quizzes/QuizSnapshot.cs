using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizSnapshot(
    Guid Id,
    string Title,
    string Code,
    IReadOnlyList<QuizSnapshotQuestion> Questions)
{
    /// <summary>
    /// System.Text.Json leaves missing <c>points</c> as 0; normalize for pre-migration snapshots.
    /// </summary>
    public QuizSnapshot WithNormalizedQuestionPoints()
    {
        if (Questions.Count == 0
            || Questions.All(question =>
                question.Points is >= QuizLimits.MinQuestionPoints and <= QuizLimits.MaxQuestionPoints))
        {
            return this;
        }

        return this with
        {
            Questions = Questions
                .Select(question => question with
                {
                    Points = QuizLimits.NormalizeQuestionPoints(question.Points)
                })
                .ToList()
        };
    }
}

public sealed record QuizSnapshotQuestion(
    Guid Id,
    string Prompt,
    QuestionType Type,
    string AcceptedAnswer,
    IReadOnlyList<QuizSnapshotChoice> Choices,
    int Points = QuizLimits.DefaultQuestionPoints,
    OpenTextRule? OpenTextRule = null);

public sealed record QuizSnapshotChoice(
    Guid Id,
    string Text,
    bool IsCorrect,
    string Match);

public static class QuizSnapshotBuilder
{
    public static QuizSnapshot FromQuiz(QuizAggregate quiz)
    {
        ArgumentNullException.ThrowIfNull(quiz);

        return new QuizSnapshot(
            quiz.Id,
            quiz.Title,
            quiz.Code,
            quiz.Questions
                .OrderBy(question => question.Order)
                .Select(question => new QuizSnapshotQuestion(
                    question.Id,
                    question.Prompt,
                    question.Type,
                    question.AcceptedAnswer,
                    question.Choices
                        .OrderBy(choice => choice.Order)
                        .Select(choice => new QuizSnapshotChoice(
                            choice.Id,
                            choice.Text,
                            choice.IsCorrect,
                            choice.Match))
                        .ToList(),
                    question.Points,
                    question.OpenTextRule))
                .ToList());
    }
}
