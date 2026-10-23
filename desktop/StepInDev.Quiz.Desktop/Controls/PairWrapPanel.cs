using Avalonia;
using Avalonia.Controls;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Two-child layout: space-between on one row when both fit; otherwise wraps the
/// second child to the next row (right-aligned), like CSS flex-wrap + space-between.
/// </summary>
public sealed class PairWrapPanel : Panel
{
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<PairWrapPanel, double>(nameof(Spacing), 8);

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    static PairWrapPanel()
    {
        AffectsMeasure<PairWrapPanel>(SpacingProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var spacing = Spacing;
        var widthConstraint = availableSize.Width;
        var childConstraint = new Size(widthConstraint, availableSize.Height);

        foreach (var child in Children)
        {
            child.Measure(childConstraint);
        }

        if (Children.Count == 0)
        {
            return default;
        }

        if (Children.Count == 1)
        {
            return Children[0].DesiredSize;
        }

        var left = Children[0].DesiredSize;
        var right = Children[1].DesiredSize;
        var sideBySideWidth = left.Width + spacing + right.Width;

        if (double.IsInfinity(widthConstraint) || sideBySideWidth <= widthConstraint)
        {
            return new Size(sideBySideWidth, Math.Max(left.Height, right.Height));
        }

        return new Size(
            Math.Max(left.Width, right.Width),
            left.Height + spacing + right.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0)
        {
            return finalSize;
        }

        if (Children.Count == 1)
        {
            var only = Children[0].DesiredSize;
            Children[0].Arrange(new Rect(0, 0, only.Width, only.Height));
            return finalSize;
        }

        var left = Children[0];
        var right = Children[1];
        var leftSize = left.DesiredSize;
        var rightSize = right.DesiredSize;
        var spacing = Spacing;
        var sideBySideWidth = leftSize.Width + spacing + rightSize.Width;

        if (sideBySideWidth <= finalSize.Width)
        {
            var rowHeight = Math.Max(leftSize.Height, rightSize.Height);
            left.Arrange(new Rect(
                0,
                (rowHeight - leftSize.Height) / 2,
                leftSize.Width,
                leftSize.Height));
            right.Arrange(new Rect(
                finalSize.Width - rightSize.Width,
                (rowHeight - rightSize.Height) / 2,
                rightSize.Width,
                rightSize.Height));
            return finalSize;
        }

        left.Arrange(new Rect(0, 0, leftSize.Width, leftSize.Height));
        right.Arrange(new Rect(
            Math.Max(0, finalSize.Width - rightSize.Width),
            leftSize.Height + spacing,
            rightSize.Width,
            rightSize.Height));
        return finalSize;
    }
}
