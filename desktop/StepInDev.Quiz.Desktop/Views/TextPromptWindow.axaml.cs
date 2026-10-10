using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StepInDev.Quiz.Desktop.Views;

public partial class TextPromptWindow : Window
{
    public TextPromptWindow()
    {
        InitializeComponent();
    }

    public required string Message { get; init; }

    public string Placeholder { get; init; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public string? Result { get; private set; }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        DataContext = this;
        InputBox.Focus();
        InputBox.SelectAll();
    }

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
