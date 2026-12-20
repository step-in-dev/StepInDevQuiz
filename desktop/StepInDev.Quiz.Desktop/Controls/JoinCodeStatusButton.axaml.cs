using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Header slot that shows the join code when ready, or an amber «Не готов» pill with issues when not.
/// </summary>
public partial class JoinCodeStatusButton : UserControl
{
    public static readonly StyledProperty<string?> CodeProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, string?>(nameof(Code), string.Empty);

    public static readonly StyledProperty<ICommand?> CopyCodeCommandProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, ICommand?>(nameof(CopyCodeCommand));

    public static readonly StyledProperty<bool> IsReadyProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, bool>(nameof(IsReady), true);

    public static readonly StyledProperty<IReadOnlyList<string>?> IssuesProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, IReadOnlyList<string>?>(nameof(Issues));

    public JoinCodeStatusButton()
    {
        InitializeComponent();
        SyncVisualState();
    }

    public string? Code
    {
        get => GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    public ICommand? CopyCodeCommand
    {
        get => GetValue(CopyCodeCommandProperty);
        set => SetValue(CopyCodeCommandProperty, value);
    }

    public bool IsReady
    {
        get => GetValue(IsReadyProperty);
        set => SetValue(IsReadyProperty, value);
    }

    public IReadOnlyList<string>? Issues
    {
        get => GetValue(IssuesProperty);
        set => SetValue(IssuesProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CodeProperty
            || change.Property == CopyCodeCommandProperty
            || change.Property == IsReadyProperty
            || change.Property == IssuesProperty)
        {
            SyncVisualState();
        }
    }

    private void SyncVisualState()
    {
        if (!HasNamedParts())
        {
            return;
        }

        CodeText.Text = Code ?? string.Empty;
        CodeButton.Command = CopyCodeCommand;
        CodeButton.IsVisible = IsReady;
        NotReadyButton.IsVisible = !IsReady;
        if (IsReady)
        {
            NotReadyButton.Flyout?.Hide();
        }

        var issues = Issues ?? [];
        IssuesList.ItemsSource = issues;
        NotReadyLabel.Text = issues.Count > 1 ? $"Не готов · {issues.Count}" : "Не готов";
        ToolTip.SetTip(NotReadyButton, TooltipFor(issues));
    }

    private bool HasNamedParts()
    {
        if (CodeText is null || CodeButton is null || NotReadyButton is null)
        {
            return false;
        }

        return NotReadyLabel is not null && IssuesList is not null;
    }

    private static string TooltipFor(IReadOnlyList<string> issues) =>
        issues.Count switch
        {
            0 => "Не готов к прохождению",
            1 => issues[0],
            _ => $"{issues[0]}\n…и ещё {issues.Count - 1} — нажмите для списка"
        };
}
