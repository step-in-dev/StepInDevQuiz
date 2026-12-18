using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StepInDev.Quiz.Desktop.Views;

public partial class TextPromptWindow : Window
{
    public TextPromptWindow()
    {
        InitializeComponent();
        InputBox.TextChanged += OnInputTextChanged;
    }

    public required string Message { get; init; }

    public string Placeholder { get; init; } = string.Empty;

    public int MaxLength { get; init; }

    public bool AllowEmpty { get; init; }

    public string Text { get; set; } = string.Empty;

    public string? Result { get; private set; }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        DataContext = this;
        UpdateOkEnabled();
        InputBox.Focus();
        InputBox.SelectAll();
    }

    private void OnInputTextChanged(object? sender, TextChangedEventArgs e) => UpdateOkEnabled();

    private void UpdateOkEnabled() =>
        OkButton.IsEnabled = AllowEmpty || !string.IsNullOrWhiteSpace(InputBox.Text);

    private void OnOkClick(object? sender, RoutedEventArgs e)
    {
        Result = Text;
        Close(Result);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Result = null;
        Close(null);
    }
}
