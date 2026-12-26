namespace StepInDev.Quiz.Application.Attempts;

public interface IAttemptRunSummary
{
    Guid Id { get; }
    string Name { get; }
    DateTimeOffset CreatedAt { get; }
    bool IsActive { get; }
    int AttemptCount { get; }
    int SubmittedCount { get; }
    DateTimeOffset? LatestActivityAt { get; }
}
