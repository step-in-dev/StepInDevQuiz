using System.Windows.Input;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class MarkScaleMenuItem : ObservableObject
{
    public const string RadioGroupName = "QuizMarkScale";

    private MarkScaleMenuItem(
        string header,
        ICommand? command,
        object? commandParameter,
        MenuItemToggleType toggleType,
        string? groupName,
        Guid? scaleId,
        bool isChecked)
    {
        Header = header;
        Command = command;
        CommandParameter = commandParameter;
        ToggleType = toggleType;
        GroupName = groupName;
        ScaleId = scaleId;
        IsChecked = isChecked;
    }

    public string Header { get; }

    public ICommand? Command { get; }

    public object? CommandParameter { get; }

    public MenuItemToggleType ToggleType { get; }

    public string? GroupName { get; }

    /// <summary>Scale id for radio rows; null for «Без шкалы», separator, and configure.</summary>
    public Guid? ScaleId { get; }

    public bool IsNoneChoice =>
        ToggleType == MenuItemToggleType.Radio && ScaleId is null && Command is not null;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    public static MarkScaleMenuItem None(ICommand setMarkScaleCommand, bool isChecked) =>
        new(
            "Без шкалы",
            setMarkScaleCommand,
            null,
            MenuItemToggleType.Radio,
            RadioGroupName,
            scaleId: null,
            isChecked);

    public static MarkScaleMenuItem Scale(
        Guid id,
        string name,
        ICommand setMarkScaleCommand,
        bool isChecked) =>
        new(
            name,
            setMarkScaleCommand,
            id,
            MenuItemToggleType.Radio,
            RadioGroupName,
            id,
            isChecked);

    public static MarkScaleMenuItem Separator() =>
        new(
            "-",
            command: null,
            commandParameter: null,
            MenuItemToggleType.None,
            groupName: null,
            scaleId: null,
            isChecked: false);

    public static MarkScaleMenuItem Configure(ICommand configureCommand) =>
        new(
            "Настроить шкалы…",
            configureCommand,
            commandParameter: null,
            MenuItemToggleType.None,
            groupName: null,
            scaleId: null,
            isChecked: false);
}
