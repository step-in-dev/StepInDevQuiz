using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// One selectable/move-target group option: shared by the strip's «Ещё»
/// overflow flyout, the contextual selection bar's flyout, and the
/// single-row move popover. Commands are bound via <c>#Root</c> in XAML
/// with <see cref="RunId"/> as the parameter.
/// </summary>
public sealed class QuizRunOptionViewModel
{
    public QuizRunOptionViewModel(Guid runId, string label, int attemptCount, bool isActive)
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

    public static QuizRunOptionViewModel FromRun(QuizRunSummary run) =>
        new(run.Id, QuizRunsController.FormatLabel(run), run.AttemptCount, run.IsActive);
}
