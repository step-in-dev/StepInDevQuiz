using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

internal static class TreeViewInteractionHelper
{
    public static TreeViewItem? FindOwningTreeViewItem(object? source)
    {
        for (var visual = source as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TreeViewItem item)
            {
                return item;
            }
        }

        return null;
    }

    public static bool IsExpandCollapseChevron(object? source)
    {
        for (var visual = source as Visual;
             visual is not null && visual is not TreeViewItem;
             visual = visual.GetVisualParent())
        {
            if (visual is ToggleButton { Name: "PART_ExpandCollapseChevron" })
            {
                return true;
            }
        }

        return false;
    }

    public static TNode? FindNodeAt<TNode>(TreeView tree, Point position)
        where TNode : class
    {
        var hit = tree.InputHitTest(position);
        for (var visual = hit as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TreeViewItem { DataContext: TNode node })
            {
                return node;
            }
        }

        return null;
    }

    public static bool TryToggleOnDoubleTap(TappedEventArgs e, Func<IExpandableTreeNode, bool> canToggle)
    {
        if (FindOwningTreeViewItem(e.Source) is not TreeViewItem { DataContext: IExpandableTreeNode node }
            || !canToggle(node)
            || IsExpandCollapseChevron(e.Source))
        {
            return false;
        }

        node.IsExpanded = !node.IsExpanded;
        e.Handled = true;
        return true;
    }

    public static void HandleSearchEscape(KeyEventArgs e, Func<bool> hasSearchText, Action clearSearch)
    {
        if (e.Key == Key.Escape && hasSearchText())
        {
            clearSearch();
            e.Handled = true;
        }
    }
}
