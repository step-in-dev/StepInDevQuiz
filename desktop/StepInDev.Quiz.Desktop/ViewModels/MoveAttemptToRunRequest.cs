namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record MoveAttemptToRunRequest(Guid AttemptId, Guid TargetRunId);
