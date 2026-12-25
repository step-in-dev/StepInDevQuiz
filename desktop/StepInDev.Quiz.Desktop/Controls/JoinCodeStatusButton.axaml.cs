using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Header slot that shows the join code when ready, or an amber «Не готов» pill with issues when not.
/// </summary>
public partial class JoinCodeStatusButton : UserControl
{
    private const string DefaultReadyToolTip = "Готов к прохождению · Копировать код";
    private const string DefaultNotReadyTitle = "Не готов к прохождению";

    public static readonly StyledProperty<string?> CodeProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, string?>(nameof(Code), string.Empty);

    public static readonly StyledProperty<ICommand?> CopyCodeCommandProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, ICommand?>(nameof(CopyCodeCommand));

    public static readonly StyledProperty<bool> IsReadyProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, bool>(nameof(IsReady), true);

    public static readonly StyledProperty<IReadOnlyList<string>?> IssuesProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, IReadOnlyList<string>?>(nameof(Issues));

    public static readonly StyledProperty<string?> ReadyToolTipProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, string?>(nameof(ReadyToolTip), DefaultReadyToolTip);

    public static readonly StyledProperty<string?> NotReadyTitleProperty =
        AvaloniaProperty.Register<JoinCodeStatusButton, string?>(nameof(NotReadyTitle), DefaultNotReadyTitle);

    private static readonly AvaloniaProperty[] VisualProperties =
    [
        CodeProperty,
        CopyCodeCommandProperty,
        IsReadyProperty,
        IssuesProperty,
        ReadyToolTipProperty,
        NotReadyTitleProperty
    ];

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

    public string? ReadyToolTip
    {
        get => GetValue(ReadyToolTipProperty);
        set => SetValue(ReadyToolTipProperty, value);
    }

    public string? NotReadyTitle
    {
        get => GetValue(NotReadyTitleProperty);
        set => SetValue(NotReadyTitleProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (VisualProperties.Contains(change.Property))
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
        ToolTip.SetTip(CodeButton, ReadyToolTip ?? DefaultReadyToolTip);
        NotReadyButton.IsVisible = !IsReady;
        if (IsReady)
        {
            NotReadyButton.Flyout?.Hide();
        }

        var notReadyTitle = NotReadyTitle ?? DefaultNotReadyTitle;
        if (NotReadyTitleText is not null)
        {
            NotReadyTitleText.Text = notReadyTitle;
        }

        var issues = Issues ?? [];
        IssuesList.ItemsSource = issues;
        NotReadyLabel.Text = issues.Count > 1 ? $"Не готов · {issues.Count}" : "Не готов";
        ToolTip.SetTip(NotReadyButton, TooltipFor(issues, notReadyTitle));
    }

    private bool HasNamedParts()
    {
        if (CodeText is null || CodeButton is null || NotReadyButton is null)
        {
            return false;
        }

        return NotReadyLabel is not null && IssuesList is not null;
    }

    private static string TooltipFor(IReadOnlyList<string> issues, string fallbackTitle) =>
        issues.Count switch
        {
            0 => fallbackTitle,
            1 => issues[0],
            _ => $"{issues[0]}\n…и ещё {issues.Count - 1} — нажмите для списка"
        };
}
