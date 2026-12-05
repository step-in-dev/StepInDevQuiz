using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Right-click menu for prompt and answer text boxes: clipboard commands plus
/// «Код в строке» and «Блок кода», so code formatting is discoverable without a toolbar per row.
/// </summary>
public static class TextBoxFormattingMenu
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "IsEnabled",
            typeof(TextBoxFormattingMenu));

    static TextBoxFormattingMenu()
    {
        IsEnabledProperty.Changed.AddClassHandler<TextBox>(OnIsEnabledChanged);
    }

    public static void SetIsEnabled(AvaloniaObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    public static bool GetIsEnabled(AvaloniaObject element) =>
        element.GetValue(IsEnabledProperty);

    internal static MenuFlyout Create(TextBox box)
    {
        var cut = Item("Вырезать", "Ctrl+X", box.Cut);
        var copy = Item("Копировать", "Ctrl+C", box.Copy);
        var paste = Item("Вставить", "Ctrl+V", box.Paste);
        var flyout = new MenuFlyout
        {
            Items =
            {
                cut,
                copy,
                paste,
                new Separator(),
                Item("Код в строке", "Ctrl+E", () => TextBoxFormatting.ToggleInlineCode(box)),
                Item("Блок кода", "Ctrl+Shift+E", () => TextBoxFormatting.InsertCodeBlock(box, TextBoxFormatting.LastCodeLanguage)),
            },
        };
        flyout.Opening += (_, _) =>
        {
            cut.IsEnabled = box.CanCut;
            copy.IsEnabled = box.CanCopy;
            paste.IsEnabled = box.CanPaste;
        };
        return flyout;
    }

    private static void OnIsEnabledChanged(TextBox box, AvaloniaPropertyChangedEventArgs args)
    {
        box.ContextFlyout = args.GetNewValue<bool>() ? Create(box) : null;
    }

    private static MenuItem Item(string header, string gesture, Action onClick)
    {
        var item = new MenuItem
        {
            Header = header,
            InputGesture = KeyGesture.Parse(gesture),
        };
        item.Click += (_, _) => onClick();
        return item;
    }
}
