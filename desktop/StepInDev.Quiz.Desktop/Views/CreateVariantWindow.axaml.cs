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

    private void OnMaterialsDragOver(object? sender, DragEventArgs e) =>
        MaterialFileDrop.HandleDragOver(e, CanAcceptDrop(e));

    private static void OnMaterialsDragLeave(object? sender, DragEventArgs e)
    {
        e.Handled = true;
    }

    private void OnMaterialsDrop(object? sender, DragEventArgs e)
    {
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
