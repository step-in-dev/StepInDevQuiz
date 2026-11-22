using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StepInDev.Quiz.Desktop.Views;

public partial class GenerateQuizWindow : Window
{
    public GenerateQuizWindow()
    {
        InitializeComponent();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        PromptBox.Focus();
    }
}
