using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StepInDev.Quiz.Desktop.Views;

public partial class GenerateCrosswordWindow : Window
{
    public GenerateCrosswordWindow()
    {
        InitializeComponent();
    }

    /// <summary>Inner prompt box of the composer (focus target on open).</summary>
    internal TextBox PromptBox => Composer.PromptBox;

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        PromptBox.Focus();
    }
}
