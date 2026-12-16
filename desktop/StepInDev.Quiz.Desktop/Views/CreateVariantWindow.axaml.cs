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

    private void OnMaterialsDragEnter(object? sender, DragEventArgs e)
    {
        var accept = CanAcceptDrop(e);
        MaterialsFrame.Classes.Set(MaterialFileDrop.DragOverClass, accept);
        MaterialFileDrop.HandleDragOver(e, accept);
    }

    private void OnMaterialsDragOver(object? sender, DragEventArgs e) =>
        OnMaterialsDragEnter(sender, e);

    private void OnMaterialsDragLeave(object? sender, DragEventArgs e)
    {
        // The chips bar is not a drop target inside this frame, so DragLeave
        // here means the drag truly left or was cancelled: clear always.
        MaterialsFrame.Classes.Remove(MaterialFileDrop.DragOverClass);
        e.Handled = true;
    }

    private void OnMaterialsDrop(object? sender, DragEventArgs e)
    {
        MaterialsFrame.Classes.Remove(MaterialFileDrop.DragOverClass);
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
