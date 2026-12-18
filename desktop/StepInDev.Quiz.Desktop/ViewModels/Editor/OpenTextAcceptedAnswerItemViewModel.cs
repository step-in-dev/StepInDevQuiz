using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class OpenTextAcceptedAnswerItemViewModel : ViewModelBase
{
    private readonly OpenTextRuleEditorViewModel _owner;

    public OpenTextAcceptedAnswerItemViewModel(OpenTextRuleEditorViewModel owner, string text)
    {
        _owner = owner;
        Text = text;
    }

    public OpenTextRuleEditorViewModel Owner => _owner;

    public bool IsMultiline => _owner.IsMultiline;

    [ObservableProperty]
    public partial string Text { get; set; }

    internal void NotifyMultilineChanged() => OnPropertyChanged(nameof(IsMultiline));

    partial void OnTextChanged(string value) => _owner.NotifyItemEdited();
}
