using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizSnapshot(
    Guid Id,
    string Title,
    string Code,
    IReadOnlyList<QuizSnapshotQuestion> Questions);

public sealed record QuizSnapshotQuestion(
    Guid Id,
    string Prompt,
    QuestionType Type,
    string AcceptedAnswer,
    IReadOnlyList<QuizSnapshotChoice> Choices);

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
                        .ToList()))
                .ToList());
    }
}
