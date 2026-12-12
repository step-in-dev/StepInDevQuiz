namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// One valid target group for moving attempts: shared by the contextual
/// selection bar's flat flyout and the single-row move popover.
/// </summary>
public sealed class QuizRunMoveTargetViewModel
{
    public QuizRunMoveTargetViewModel(Guid runId, string label, int attemptCount, bool isActive)
    {
        RunId = runId;
        Label = label;
        AttemptCount = attemptCount;
        IsActive = isActive;
    }

    public Guid RunId { get; }

    public string Label { get; }

    public int AttemptCount { get; }

    public bool IsActive { get; }

    public string MenuHeader => IsActive
        ? $"{Label} ({AttemptCount}) • текущая"
        : $"{Label} ({AttemptCount})";

    public string CountText => $"({AttemptCount})";
}
