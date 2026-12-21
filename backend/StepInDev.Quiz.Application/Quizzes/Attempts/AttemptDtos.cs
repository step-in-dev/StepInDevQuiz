using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record TakingSettingsResponse(
    bool CollectStudentInfo,
    int? TimeLimitMinutes = null,
    bool Practice = false);

public sealed record CreateAttemptRequest(string FullName);

public sealed record CreateAttemptResponse(Guid AttemptId, DateTimeOffset OpenedAt);

public sealed record QuizAttemptSummary(
    Guid Id,
    string FullName,
    QuizAttemptStatus Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? SubmittedAt,
    int? Correct,
    int? Total,
    int? FocusLossCount = null,
    string? ClientIpAddress = null,
    DateTimeOffset? ProgressUpdatedAt = null,
    int? CurrentQuestion = null,
    int? QuestionCount = null,
    Guid RunId = default,
    string? ClientHostName = null);

public sealed record QuizAttemptDetail(
    Guid Id,
    string? AnswersJson,
    string? GradeJson,
    string? QuizSnapshotJson,
    IReadOnlyDictionary<Guid, string>? QuestionImageIds = null);
