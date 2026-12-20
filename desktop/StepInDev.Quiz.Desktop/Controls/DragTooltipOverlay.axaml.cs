using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Floating dark pill shown while dragging (library tree, results panel).
/// Positioned via <see cref="Show"/> against the drag overlay host bounds.
/// </summary>
public partial class DragTooltipOverlay : UserControl
{
    private static readonly Vector TooltipOffset = new(16, 12);
    private Size _measuredSize;

    public DragTooltipOverlay()
    {
        InitializeComponent();
    }

    public void Show(string title, string subtitle, Point pointerInHost, Size hostSize, bool forceMeasure = false)
    {
        var textChanged = TitleBlock.Text != title || SubtitleBlock.Text != subtitle;
        if (textChanged)
        {
            TitleBlock.Text = title;
            SubtitleBlock.Text = subtitle;
        }

        var shouldMeasure = forceMeasure;
        if (!DragTooltip.IsVisible)
        {
            DragTooltip.IsVisible = true;
            shouldMeasure = true;
        }

        if (shouldMeasure || textChanged)
        {
            DragTooltip.Measure(Size.Infinity);
            DragTooltip.Arrange(new Rect(DragTooltip.DesiredSize));
            _measuredSize = DragTooltip.DesiredSize;
        }

        Position(pointerInHost, hostSize);
    }

    public void Hide()
    {
        DragTooltip.IsVisible = false;
        _measuredSize = default;
    }

    internal bool IsTooltipVisible => DragTooltip.IsVisible;

    private void Position(Point pointerInHost, Size hostSize)
    {
        var transform = (TranslateTransform)DragTooltip.RenderTransform!;
        var x = pointerInHost.X + TooltipOffset.X;
        var y = pointerInHost.Y + TooltipOffset.Y;
        var size = _measuredSize;
        if (size == default && DragTooltip.Bounds is { Width: > 0, Height: > 0 } bounds)
        {
            size = bounds.Size;
        }

        if (hostSize.Width > 0 && size.Width > 0)
        {
            x = Math.Clamp(x, 0, Math.Max(0, hostSize.Width - size.Width));
        }

        if (hostSize.Height > 0 && size.Height > 0)
        {
            y = Math.Clamp(y, 0, Math.Max(0, hostSize.Height - size.Height));
        }

        transform.X = x;
        transform.Y = y;
    }
}
