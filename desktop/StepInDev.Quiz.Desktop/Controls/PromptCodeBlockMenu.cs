using Avalonia.Controls;
using Avalonia.VisualTree;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Language menu for the prompt toolbar's «Блок кода» button.
/// One menu is shared by every question card and acts on the card it was opened from.
/// </summary>
internal static class PromptCodeBlockMenu
{
    private static MenuFlyout? _shared;

    internal static MenuFlyout Shared => _shared ??= Create();

    public static void ShowAt(Control anchor)
    {
        var flyout = Shared;
        if (flyout.IsOpen && ReferenceEquals(flyout.Target, anchor))
        {
            flyout.Hide();
            return;
        }

        flyout.ShowAt(anchor);
    }

    private static MenuFlyout Create()
    {
        var flyout = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        flyout.Items.Add(Item(flyout, "Python", "python"));
        flyout.Items.Add(Item(flyout, "Pascal", "pascal"));
        flyout.Items.Add(Item(flyout, "Без подсветки", string.Empty));
        return flyout;
    }

    private static MenuItem Item(MenuFlyout flyout, string header, string language)
    {
        var item = new MenuItem
        {
            Header = header,
            Tag = language,
        };
        item.Click += (_, _) =>
        {
            if (flyout.Target is Control target
                && target.FindAncestorOfType<PromptEditorControl>() is { } editor)
            {
                editor.InsertCodeBlockFromMenu(language);
            }
        };
        return item;
    }
}
