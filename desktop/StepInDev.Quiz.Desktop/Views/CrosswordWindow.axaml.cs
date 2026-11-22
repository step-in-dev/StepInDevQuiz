using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StepInDev.Quiz.Desktop.Views;

public partial class CrosswordWindow : Window
{
    public CrosswordWindow()
    {
        InitializeComponent();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        TitleBox.Focus();
    }
}
