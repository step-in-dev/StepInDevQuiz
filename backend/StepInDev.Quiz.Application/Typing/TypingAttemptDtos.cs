using StepInDev.Quiz.Application.Attempts;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Typing;

public sealed record TypingTakingSettingsResponse(
    bool Practice);

public sealed record TypingProgressRequest(
    Guid AttemptId,
    int TypedChars,
    int TotalChars);

public sealed record TypingSubmitRequest(
    Guid AttemptId,
    int ElapsedMs,
    int TotalKeystrokes,
    int CorrectKeystrokes,
    int ErrorCount,
    IReadOnlyList<string>? WeakChars = null,
    string? FullName = null);

public sealed record TypingSubmitResponse(
    int Cpm,
    double Accuracy,
    int ErrorCount,
    int ElapsedMs,
    IReadOnlyList<string> WeakChars);

public sealed record TypingAttemptSummary(
    Guid Id,
    string FullName,
    QuizAttemptStatus Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ProgressUpdatedAt,
    int? TypedChars,
    int? TotalChars,
    int? ElapsedMs,
    int? ErrorCount,
    int? Cpm,
    double? Accuracy,
    string? WeakChars,
    string? ClientIpAddress,
    string? ClientHostName,
    Guid RunId);

public sealed record TypingRunSummary(
    Guid Id,
    Guid TypingTextId,
    string Name,
    DateTimeOffset CreatedAt,
    bool IsActive,
    int AttemptCount,
    int SubmittedCount,
    DateTimeOffset? LatestActivityAt) : IAttemptRunSummary;

public sealed record TypingRunsOverview(
    IReadOnlyList<TypingRunSummary> Runs,
    DateTimeOffset? TextLastAttemptAt);

public sealed record TypingRunMoveResult(
    TypingRunSummary NewRun,
    int MovedCount);
