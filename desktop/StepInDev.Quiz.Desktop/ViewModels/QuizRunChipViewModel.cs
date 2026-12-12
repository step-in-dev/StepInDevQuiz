using System.Windows.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// One pill/chip in the horizontal group strip of the Results panel.
/// The «Все» chip has a null <see cref="RunId"/>.
/// </summary>
public sealed class QuizRunChipViewModel : ViewModelBase
{
    private QuizRunChipViewModel(
        Guid? runId,
        string label,
        int attemptCount,
        bool isActive,
        bool isSelected,
        ICommand? selectCommand)
    {
        RunId = runId;
        Label = label;
        AttemptCount = attemptCount;
        IsActive = isActive;
        IsSelected = isSelected;
        SelectCommand = selectCommand;
    }

    public Guid? RunId { get; }

    public string Label { get; }

    public int AttemptCount { get; }

    public bool IsActive { get; }

    public bool IsSelected { get; }

    public bool IsAllRuns => RunId is null;

    public bool CanManage => !IsAllRuns;

    public bool ShowChipMenuButton => IsSelected && !IsAllRuns;

    public bool CanMakeActive => !IsAllRuns && !IsActive;

    public ICommand? SelectCommand { get; }

    public string ChipText => $"{Label} ({AttemptCount})";

    public string ToolTipText
    {
        get
        {
            if (IsAllRuns)
            {
                return "Показать попытки всех групп вместе";
            }

            return IsActive
                ? $"{Label} — текущая группа. Сюда попадают новые попытки учеников."
                : $"{Label} — прошлая группа ({AttemptCount}). ПКМ для действий.";
        }
    }

    public static QuizRunChipViewModel ForRun(
        QuizRunSummary run,
        ICommand? selectCommand,
        bool isSelected) =>
        new(
            run.Id,
            QuizRunsController.FormatLabel(run),
            run.AttemptCount,
            run.IsActive,
            isSelected,
            selectCommand);

    public static QuizRunChipViewModel AllRuns(
        int totalAttemptCount,
        ICommand? selectCommand,
        bool isSelected) =>
        new(
            runId: null,
            "Все",
            totalAttemptCount,
            isActive: false,
            isSelected,
            selectCommand);
}
