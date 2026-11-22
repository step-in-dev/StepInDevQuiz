using Avalonia;
using Avalonia.Controls;

namespace StepInDev.Quiz.Desktop.Controls;

public partial class LlmGenerationProgress : UserControl
{
    public static readonly StyledProperty<string> HintProperty =
        AvaloniaProperty.Register<LlmGenerationProgress, string>(nameof(Hint), string.Empty);

    public LlmGenerationProgress()
    {
        InitializeComponent();
    }

    public string Hint
    {
        get => GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }
}
