using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class CreateVariantWindow : Window
{
    public CreateVariantWindow()
    {
        InitializeComponent();
    }

    private void OnMaterialsDragEnter(object? sender, DragEventArgs e) =>
        MaterialFileDrop.HandleDragOver(e, CanAcceptDrop(e));

    private void OnMaterialsDragOver(object? sender, DragEventArgs e)
    {
        var accept = CanAcceptDrop(e);
        MaterialsFrame.Classes.Set("drag-over", accept);
        MaterialFileDrop.HandleDragOver(e, accept);
    }

    private void OnMaterialsDragLeave(object? sender, DragEventArgs e)
    {
        // DragLeave also fires when crossing from the frame padding into the
        // chips bar inside it; only clear the highlight when the pointer
        // actually leaves the frame.
        var point = e.GetPosition(MaterialsFrame);
        if (point.X < 0 || point.Y < 0
            || point.X > MaterialsFrame.Bounds.Width || point.Y > MaterialsFrame.Bounds.Height)
        {
            MaterialsFrame.Classes.Remove("drag-over");
        }

        e.Handled = true;
    }

    private void OnMaterialsDrop(object? sender, DragEventArgs e)
    {
        MaterialsFrame.Classes.Remove("drag-over");
        if (DataContext is CreateVariantViewModel viewModel && !viewModel.Materials.IsBusy)
        {
            viewModel.Materials.AddDroppedPaths(MaterialFileDrop.TryGetPaths(e));
        }

        e.Handled = true;
    }

    private bool CanAcceptDrop(DragEventArgs e) =>
        DataContext is CreateVariantViewModel viewModel
        && !viewModel.Materials.IsBusy
        && MaterialFileDrop.HasFiles(e);
}
