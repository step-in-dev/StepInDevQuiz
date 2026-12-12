using System.Windows.Input;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// One item in the «Ещё» overflow flyout of the group strip: runs that do
/// not fit into the visible chips. Its command parameter is <see cref="RunId"/>.
/// </summary>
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

    /// <summary>Run id passed to the select-by-id command.</summary>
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
        var header = run.IsActive ? $"{label} ({run.AttemptCount}) • текущая" : $"{label} ({run.AttemptCount})";
        return new QuizRunMenuItemViewModel(
            header,
            run.Id,
            selectCommand,
            MenuItemToggleType.Radio,
            RadioGroupName,
            isChecked);
    }
}
