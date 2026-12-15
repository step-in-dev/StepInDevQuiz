using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Framed generation prompt composer: borderless multi-line prompt box on top,
/// material chips footer below. Dropped files and folders become material chips.
/// </summary>
public partial class PromptMaterialsComposer : UserControl
{
    public static readonly StyledProperty<string?> PromptProperty =
        AvaloniaProperty.Register<PromptMaterialsComposer, string?>(
            nameof(Prompt),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> PlaceholderProperty =
        AvaloniaProperty.Register<PromptMaterialsComposer, string?>(nameof(Placeholder));

    public static readonly StyledProperty<MaterialPickerViewModel?> MaterialsProperty =
        AvaloniaProperty.Register<PromptMaterialsComposer, MaterialPickerViewModel?>(nameof(Materials));

    public static readonly StyledProperty<bool> IsBusyProperty =
        AvaloniaProperty.Register<PromptMaterialsComposer, bool>(nameof(IsBusy));

    public PromptMaterialsComposer()
    {
        InitializeComponent();
    }

    public string? Prompt
    {
        get => GetValue(PromptProperty);
        set => SetValue(PromptProperty, value);
    }

    public string? Placeholder
    {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public MaterialPickerViewModel? Materials
    {
        get => GetValue(MaterialsProperty);
        set => SetValue(MaterialsProperty, value);
    }

    public bool IsBusy
    {
        get => GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    /// <summary>The inner prompt box (focus/edit target for the owning window).</summary>
    internal TextBox PromptBox => PromptTextBox;

    private void OnComposerDragEnter(object? sender, DragEventArgs e) =>
        MaterialFileDrop.HandleDragOver(e, CanAcceptDrop(e));

    private void OnComposerDragOver(object? sender, DragEventArgs e)
    {
        var accept = CanAcceptDrop(e);
        Frame.Classes.Set("drag-over", accept);
        MaterialFileDrop.HandleDragOver(e, accept);
    }

    private void OnComposerDragLeave(object? sender, DragEventArgs e)
    {
        // DragLeave also fires when crossing from the prompt box into the
        // chips bar inside this frame; only clear the highlight when the
        // pointer actually leaves the frame.
        if (IsOutsideFrame(e))
        {
            Frame.Classes.Remove("drag-over");
        }

        e.Handled = true;
    }

    private void OnComposerDrop(object? sender, DragEventArgs e)
    {
        Frame.Classes.Remove("drag-over");
        if (Materials is { } picker && !IsBusy && !picker.IsBusy)
        {
            picker.AddDroppedPaths(MaterialFileDrop.TryGetPaths(e));
        }

        e.Handled = true;
    }

    private bool CanAcceptDrop(DragEventArgs e) =>
        !IsBusy && Materials is { IsBusy: false } && MaterialFileDrop.HasFiles(e);

    private bool IsOutsideFrame(DragEventArgs e)
    {
        var point = e.GetPosition(Frame);
        return point.X < 0 || point.Y < 0
            || point.X > Frame.Bounds.Width || point.Y > Frame.Bounds.Height;
    }
}
