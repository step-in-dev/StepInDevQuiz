using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Abstractions;

public sealed record QuizAttemptListRow(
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
