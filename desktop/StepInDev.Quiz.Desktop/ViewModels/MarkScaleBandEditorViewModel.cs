using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MarkScaleBandEditorViewModel : ViewModelBase
{
    public MarkScaleBandEditorViewModel(
        int fromPercent = 0,
        int toPercent = 100,
        string label = "",
        bool isFromEditable = true)
    {
        FromPercent = fromPercent;
        ToPercent = toPercent;
        Label = label;
        IsFromEditable = isFromEditable;
    }

    [ObservableProperty]
    public partial decimal? FromPercent { get; set; }

    [ObservableProperty]
    public partial int ToPercent { get; set; }

    [ObservableProperty]
    public partial string Label { get; set; }

    [ObservableProperty]
    public partial bool IsFromEditable { get; set; }
}
