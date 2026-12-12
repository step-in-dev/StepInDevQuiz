using System.Windows.Input;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizRunMenuItemViewModel : ObservableObject
{
    public const string RadioGroupName = "QuizRunSelection";

    private QuizRunMenuItemViewModel(
        string header,
        Guid? runId,
        ICommand? command,
        MenuItemToggleType toggleType,
        string? groupName,
        bool isChecked)
    {
        Header = header;
        RunId = runId;
        Command = command;
        ToggleType = toggleType;
        GroupName = groupName;
        IsChecked = isChecked;
    }

    public string Header { get; }

    /// <summary>Run id for radio rows; null for «Все проведения», separators, and the new-run action.</summary>
    public Guid? RunId { get; }

    public ICommand? Command { get; }

    public MenuItemToggleType ToggleType { get; }

    public string? GroupName { get; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    public static QuizRunMenuItemViewModel Run(
        QuizRunSummary run,
        ICommand? selectCommand,
        bool isChecked)
    {
        var label = QuizRunsController.FormatLabel(run);
        var header = run.IsActive ? $"{label} ({run.AttemptCount}) • текущее" : $"{label} ({run.AttemptCount})";
        return new QuizRunMenuItemViewModel(
            header,
            run.Id,
            selectCommand,
            MenuItemToggleType.Radio,
            RadioGroupName,
            isChecked);
    }

    public static QuizRunMenuItemViewModel AllRuns(
        int totalAttempts,
        ICommand? selectCommand,
        bool isChecked) =>
        new(
            $"Все проведения ({totalAttempts})",
            runId: null,
            selectCommand,
            MenuItemToggleType.Radio,
            RadioGroupName,
            isChecked);

    public static QuizRunMenuItemViewModel Separator() =>
        new(
            "-",
            runId: null,
            command: null,
            MenuItemToggleType.None,
            groupName: null,
            isChecked: false);

    public static QuizRunMenuItemViewModel NewRun(ICommand? startNewCommand) =>
        new(
            "Новое проведение…",
            runId: null,
            startNewCommand,
            MenuItemToggleType.None,
            groupName: null,
            isChecked: false);

    public bool IsAllRunsChoice =>
        ToggleType == MenuItemToggleType.Radio && RunId is null && Command is not null;
}
