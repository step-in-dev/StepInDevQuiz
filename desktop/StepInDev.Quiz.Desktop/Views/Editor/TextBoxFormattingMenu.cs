using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Right-click menu for prompt and answer text boxes: clipboard commands plus
/// «Код в строке» and «Блок кода», so code formatting is discoverable without a toolbar per row.
/// One menu is shared by every text box and acts on the box it was opened for.
/// </summary>
public static class TextBoxFormattingMenu
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "IsEnabled",
            typeof(TextBoxFormattingMenu));

    private static MenuFlyout? _shared;

    static TextBoxFormattingMenu()
    {
        IsEnabledProperty.Changed.AddClassHandler<TextBox>(OnIsEnabledChanged);
    }

    public static void SetIsEnabled(AvaloniaObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    public static bool GetIsEnabled(AvaloniaObject element) =>
        element.GetValue(IsEnabledProperty);

    internal static MenuFlyout Shared => _shared ??= Create();

    private static MenuFlyout Create()
    {
        var flyout = new MenuFlyout();
        var cut = Item(flyout, "Вырезать", "Ctrl+X", static box => box.Cut());
        var copy = Item(flyout, "Копировать", "Ctrl+C", static box => box.Copy());
        var paste = Item(flyout, "Вставить", "Ctrl+V", static box => box.Paste());
        flyout.Items.Add(cut);
        flyout.Items.Add(copy);
        flyout.Items.Add(paste);
        flyout.Items.Add(new Separator());
        flyout.Items.Add(Item(flyout, "Код в строке", "Ctrl+E", TextBoxFormatting.ToggleInlineCode));
        flyout.Items.Add(Item(flyout, "Блок кода", "Ctrl+Shift+E", static box =>
            TextBoxFormatting.InsertCodeBlock(box, TextBoxFormatting.LastCodeLanguage)));
        flyout.Opening += (_, _) =>
        {
            var box = flyout.Target as TextBox;
            cut.IsEnabled = box?.CanCut == true;
            copy.IsEnabled = box?.CanCopy == true;
            paste.IsEnabled = box?.CanPaste == true;
        };
        return flyout;
    }

    private static void OnIsEnabledChanged(TextBox box, AvaloniaPropertyChangedEventArgs args)
    {
        box.ContextFlyout = args.GetNewValue<bool>() ? Shared : null;
    }

    private static MenuItem Item(MenuFlyout flyout, string header, string gesture, Action<TextBox> onClick)
    {
        var item = new MenuItem
        {
            Header = header,
            InputGesture = KeyGesture.Parse(gesture),
        };
        item.Click += (_, _) =>
        {
            if (flyout.Target is TextBox box)
            {
                onClick(box);
            }
        };
        return item;
    }
}
