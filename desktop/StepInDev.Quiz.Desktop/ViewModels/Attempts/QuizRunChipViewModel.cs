using StepInDev.Quiz.Application.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// One pill/chip in the horizontal group strip of the Results panel.
/// Selection is bound via <c>#Root</c> in XAML, so the chip carries no command.
/// </summary>
public sealed class QuizRunChipViewModel
{
    private QuizRunChipViewModel(
        Guid runId,
        string label,
        int attemptCount,
        bool isActive,
        bool isSelected)
    {
        RunId = runId;
        Label = label;
        AttemptCount = attemptCount;
        IsActive = isActive;
        IsSelected = isSelected;
    }

    public Guid RunId { get; }

    public string Label { get; }

    public int AttemptCount { get; }

    public bool IsActive { get; }

    public bool IsSelected { get; }

    public bool ShowChipMenuButton => IsSelected;

    public bool CanMakeActive => !IsActive;

    public string ChipText => $"{Label} ({AttemptCount})";

    public string ToolTipText => IsActive
        ? $"{Label} — текущая группа. Сюда попадают новые попытки учеников."
        : $"{Label} — прошлая группа ({AttemptCount}). ПКМ для действий.";

    public static QuizRunChipViewModel ForRun(
        IAttemptRunSummary run,
        bool isSelected) =>
        new(
            run.Id,
            QuizRunsController.FormatLabel(run),
            run.AttemptCount,
            run.IsActive,
            isSelected);
}
