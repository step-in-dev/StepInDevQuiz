using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StepInDev.Quiz.Desktop.Views;

public partial class ConfirmWindow : Window
{
    public ConfirmWindow()
    {
        InitializeComponent();
    }

    public required string Message { get; init; }

    public bool Confirmed { get; private set; }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        DataContext = this;
    }

    private void OnYesClick(object? sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close(true);
    }

    private void OnNoClick(object? sender, RoutedEventArgs e)
    {
        Confirmed = false;
        Close(false);
    }
}
