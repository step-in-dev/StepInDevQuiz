namespace StepInDev.Quiz.Application.Abstractions;

public sealed record QuizAttemptSnapshotRow(
    Guid Id,
    DateTimeOffset SubmittedAt,
    string? AnswersJson,
    string? GradeJson,
    string? QuizSnapshotJson);
