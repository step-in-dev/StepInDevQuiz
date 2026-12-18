using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.UITests.Support;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuizAttemptAnswersWindowLayoutTests
{
    [AvaloniaTest]
    public void ScrollableContent_DoesNotOverlapVerticalScrollBar()
    {
        var window = AttemptAnswersWindowHelpers.ShowScrollableWithActions();
        try
        {
            var scrollViewer = window.GetVisualDescendants().OfType<ScrollViewer>().First();
            var verticalScrollBar = scrollViewer.GetVisualDescendants()
                .OfType<ScrollBar>()
                .Single(sb => ReferenceEquals(sb.TemplatedParent, scrollViewer)
                    && sb.Orientation == Avalonia.Layout.Orientation.Vertical);
            var itemsControl = scrollViewer.GetVisualDescendants().OfType<ItemsControl>().First();
            var acceptButton = itemsControl.GetVisualDescendants()
                .OfType<Button>()
                .First(b => string.Equals(b.Content as string, "Зачесть", StringComparison.Ordinal));
            var codeBlock = itemsControl.GetVisualDescendants()
                .OfType<Border>()
                .First(b => b.Classes.Contains("prompt-preview-code"));

            Assert.That(scrollViewer.AllowAutoHide, Is.True);
            Assert.That(verticalScrollBar.IsVisible, Is.True);
            Assert.That(verticalScrollBar.Bounds.Width, Is.GreaterThan(0));

            AssertNoOverlap(window, verticalScrollBar, itemsControl, acceptButton, codeBlock);

            var scrollBarBounds = GetBoundsInWindow(verticalScrollBar, window);
            window.MouseMove(scrollBarBounds.Center);
            Dispatcher.UIThread.RunJobs();

            AssertNoOverlap(window, verticalScrollBar, itemsControl, acceptButton, codeBlock);
        }
        finally
        {
            window.Close();
        }
    }

    private static void AssertNoOverlap(
        Window window,
        ScrollBar verticalScrollBar,
        ItemsControl itemsControl,
        Button acceptButton,
        Border codeBlock)
    {
        var scrollBarLeft = GetBoundsInWindow(verticalScrollBar, window).Left;
        var itemsRight = GetBoundsInWindow(itemsControl, window).Right;
        var buttonRight = GetBoundsInWindow(acceptButton, window).Right;
        var codeBlockRight = GetBoundsInWindow(codeBlock, window).Right;

        Assert.That(itemsRight, Is.LessThanOrEqualTo(scrollBarLeft),
            "ItemsControl overlaps vertical ScrollBar.");
        Assert.That(buttonRight, Is.LessThanOrEqualTo(scrollBarLeft),
            "Override button overlaps vertical ScrollBar.");
        Assert.That(codeBlockRight, Is.LessThanOrEqualTo(scrollBarLeft),
            "Code block overlaps vertical ScrollBar.");
    }

    private static Rect GetBoundsInWindow(Visual control, Window window)
    {
        var topLeft = control.TranslatePoint(default, window)
            ?? throw new AssertionException($"Could not translate bounds of {control.GetType().Name}.");
        return new Rect(topLeft, control.Bounds.Size);
    }
}
