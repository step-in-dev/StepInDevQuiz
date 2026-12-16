using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>Shared drag-and-drop plumbing for material file paths.</summary>
internal static class MaterialFileDrop
{
    public const string DragOverClass = "drag-over";

    public static bool HasFiles(DragEventArgs e) => TryGetPaths(e).Count > 0;

    public static IReadOnlyList<string> TryGetPaths(DragEventArgs e)
    {
        if (e.DataTransfer is null || !e.DataTransfer.Contains(DataFormat.File))
        {
            return [];
        }

        return e.DataTransfer.TryGetFiles()?
            .Select(file => file.TryGetLocalPath())
            .Where(path => path is not null)
            .Select(path => path!)
            .ToList() ?? [];
    }

    public static void SetDragEffects(DragEventArgs e, bool accept) =>
        e.DragEffects = accept ? DragDropEffects.Copy : DragDropEffects.None;

    public static void HandleDragOver(DragEventArgs e, bool accept)
    {
        SetDragEffects(e, accept);
        e.Handled = true;
    }
}

/// <summary>
/// Wrapping material chips with a <c>+</c> flyout (built-in toggles plus native
/// file/folder pickers). DataContext is a <see cref="MaterialPickerViewModel"/>.
/// </summary>
public partial class MaterialChipsBar : UserControl
{
    public MaterialChipsBar()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Inside a host drop frame the frame stays the single drop target:
        // the bar must not become a target itself, otherwise crossing its
        // boundary flickers the frame highlight and a cancelled drag (Esc)
        // can leave the highlight stuck. Standalone, the bar is the target.
        if (IsInsideDropFrame())
        {
            DragDrop.SetAllowDrop(this, false);
        }
    }

    private void OnAddFilesClick(object? sender, RoutedEventArgs e) =>
        HideFlyoutAndExecute(sender, picker => picker.AddFilesCommand);

    private void OnAddFolderClick(object? sender, RoutedEventArgs e) =>
        HideFlyoutAndExecute(sender, picker => picker.AddFolderCommand);

    // Capture the picker and close the flyout before starting the native
    // picker. (Binding Command on the menu buttons instead would invoke the
    // picker while the flyout is still open, and hiding synchronously from
    // Click would detach the popup and clear the button's Command.)
    private void HideFlyoutAndExecute(
        object? sender,
        Func<MaterialPickerViewModel, IAsyncRelayCommand> command)
    {
        if ((sender as Control)?.DataContext is not MaterialPickerViewModel picker)
        {
            return;
        }

        AddButton.Flyout?.Hide();
        var relayCommand = command(picker);
        if (relayCommand.CanExecute(null))
        {
            _ = relayCommand.ExecuteAsync(null);
        }
    }

    // These handlers run only when the bar itself is the drop target
    // (standalone): inside a host drop frame AllowDrop is disabled above,
    // so drag events route straight to the frame instead.
    private void OnMaterialDragEnter(object? sender, DragEventArgs e) =>
        MaterialFileDrop.HandleDragOver(e, CanAcceptDrop(e));

    private void OnMaterialDragOver(object? sender, DragEventArgs e) =>
        MaterialFileDrop.HandleDragOver(e, CanAcceptDrop(e));

    private void OnMaterialDrop(object? sender, DragEventArgs e)
    {
        // Hosts with their own drop frame (prompt composer, create-variant
        // frame) own the drop so their drag-over highlight clears; the bar
        // handles drops only when standalone.
        if (IsInsideDropFrame())
        {
            return;
        }

        if (DataContext is MaterialPickerViewModel picker && !picker.IsBusy)
        {
            picker.AddDroppedPaths(MaterialFileDrop.TryGetPaths(e));
        }

        e.Handled = true;
    }

    private bool IsInsideDropFrame() =>
        this.FindAncestorOfType<PromptMaterialsComposer>() is not null
        || this.GetVisualAncestors().OfType<Border>()
            .Any(border => border.Classes.Contains("composer-frame"));

    private bool CanAcceptDrop(DragEventArgs e) =>
        DataContext is MaterialPickerViewModel picker
        && !picker.IsBusy
        && MaterialFileDrop.HasFiles(e);
}
