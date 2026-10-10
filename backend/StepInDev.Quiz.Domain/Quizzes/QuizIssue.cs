namespace StepInDev.Quiz.Domain.Quizzes;

public sealed record QuizIssue(Guid? QuestionId, int? QuestionNumber, string Message);
