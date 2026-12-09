namespace StepInDev.Quiz.Domain.Attempts;

public sealed record QuizAttemptProgress(
    int Correct,
    int Total,
    string AnswersJson,
    string GradeJson,
    string QuizSnapshotJson,
    DateTimeOffset Timestamp,
    int? FocusLossCount = null,
    string? ClientIpAddress = null,
    int? CurrentQuestion = null,
    int? QuestionCount = null);
