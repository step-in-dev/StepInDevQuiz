using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Two-child layout: space-between on one row when both fit; otherwise wraps the
/// second child to the next row (right-aligned), like CSS flex-wrap + space-between.
/// Set <see cref="StretchFirstChild"/> when the leading child should grow (e.g. a title).
/// </summary>
public sealed class PairWrapPanel : Panel
{
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<PairWrapPanel, double>(nameof(Spacing), 8);

    public static readonly StyledProperty<bool> StretchFirstChildProperty =
        AvaloniaProperty.Register<PairWrapPanel, bool>(nameof(StretchFirstChild));

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public bool StretchFirstChild
    {
        get => GetValue(StretchFirstChildProperty);
        set => SetValue(StretchFirstChildProperty, value);
    }

    static PairWrapPanel()
    {
        AffectsMeasure<PairWrapPanel>(SpacingProperty, StretchFirstChildProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return StretchFirstChild
            ? MeasureStretch(availableSize)
            : MeasureNatural(availableSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        return StretchFirstChild
            ? ArrangeStretch(finalSize)
            : ArrangeNatural(finalSize);
    }

    private Size MeasureNatural(Size availableSize)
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

    private Size ArrangeNatural(Size finalSize)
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

    private Size MeasureStretch(Size availableSize)
    {
        var spacing = Spacing;
        var widthConstraint = availableSize.Width;
        var heightConstraint = availableSize.Height;

        if (Children.Count == 0)
        {
            return default;
        }

        if (Children.Count == 1)
        {
            Children[0].Measure(availableSize);
            var only = Children[0].DesiredSize;
            if (double.IsInfinity(widthConstraint))
            {
                return only;
            }

            return new Size(widthConstraint, only.Height);
        }

        var left = Children[0];
        var right = Children[1];
        var leftMinWidth = EffectiveMinWidth(left);

        right.Measure(new Size(double.PositiveInfinity, heightConstraint));
        var rightSize = right.DesiredSize;

        if (double.IsInfinity(widthConstraint))
        {
            left.Measure(new Size(double.PositiveInfinity, heightConstraint));
            var leftSize = left.DesiredSize;
            return new Size(
                leftSize.Width + spacing + rightSize.Width,
                Math.Max(leftSize.Height, rightSize.Height));
        }

        var remainingForLeft = widthConstraint - spacing - rightSize.Width;
        if (remainingForLeft >= leftMinWidth)
        {
            left.Measure(new Size(remainingForLeft, heightConstraint));
            var leftSize = left.DesiredSize;
            var leftNeeded = Math.Max(leftSize.Width, leftMinWidth);
            if (leftNeeded + spacing + rightSize.Width <= widthConstraint)
            {
                return new Size(
                    widthConstraint,
                    Math.Max(leftSize.Height, rightSize.Height));
            }
        }

        left.Measure(new Size(widthConstraint, heightConstraint));
        return new Size(
            widthConstraint,
            left.DesiredSize.Height + spacing + rightSize.Height);
    }

    private Size ArrangeStretch(Size finalSize)
    {
        if (Children.Count == 0)
        {
            return finalSize;
        }

        if (Children.Count == 1)
        {
            var only = Children[0].DesiredSize;
            Children[0].Arrange(new Rect(0, 0, finalSize.Width, only.Height));
            return finalSize;
        }

        var left = Children[0];
        var right = Children[1];
        var leftSize = left.DesiredSize;
        var rightSize = right.DesiredSize;
        var spacing = Spacing;
        var leftMinWidth = EffectiveMinWidth(left);
        var leftNeeded = Math.Max(leftSize.Width, leftMinWidth);
        var canFitSideBySide = leftNeeded + spacing + rightSize.Width <= finalSize.Width;

        if (canFitSideBySide)
        {
            var rowHeight = Math.Max(leftSize.Height, rightSize.Height);
            var leftWidth = Math.Max(leftMinWidth, finalSize.Width - spacing - rightSize.Width);
            left.Arrange(new Rect(
                0,
                (rowHeight - leftSize.Height) / 2,
                leftWidth,
                leftSize.Height));
            right.Arrange(new Rect(
                finalSize.Width - rightSize.Width,
                (rowHeight - rightSize.Height) / 2,
                rightSize.Width,
                rightSize.Height));
            return finalSize;
        }

        left.Arrange(new Rect(0, 0, finalSize.Width, leftSize.Height));
        right.Arrange(new Rect(
            Math.Max(0, finalSize.Width - rightSize.Width),
            leftSize.Height + spacing,
            rightSize.Width,
            rightSize.Height));
        return finalSize;
    }

    private static double EffectiveMinWidth(Layoutable child)
    {
        var minWidth = child.MinWidth;
        return double.IsNaN(minWidth) || double.IsInfinity(minWidth) ? 0 : minWidth;
    }
}
