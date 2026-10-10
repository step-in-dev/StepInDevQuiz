using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizWorkspaceView : UserControl
{
    private static readonly DataFormat<string> QuizIdFormat =
        DataFormat.CreateStringApplicationFormat("x-stepindev-quiz-id");

    public QuizWorkspaceView()
    {
        InitializeComponent();
        QuizTree.AddHandler(InputElement.PointerPressedEvent, OnTreePointerPressed, handledEventsToo: true);
        QuizTree.AddHandler(DragDrop.DragOverEvent, OnTreeDragOver);
        QuizTree.AddHandler(DragDrop.DropEvent, OnTreeDrop);
    }

    private async void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(QuizTree).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (FindNodeAt(e.GetPosition(QuizTree)) is not QuizNodeViewModel quiz)
        {
            return;
        }

        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(QuizIdFormat, quiz.Id.ToString("N")));
        await DragDrop.DoDragDropAsync(e, transfer, DragDropEffects.Move);
    }

    private void OnTreeDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = TryGetDraggedQuizId(e.DataTransfer, out _)
            ? DragDropEffects.Move
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnTreeDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (!TryGetDraggedQuizId(e.DataTransfer, out var quizId))
        {
            return;
        }

        if (DataContext is not QuizWorkspaceViewModel workspace)
        {
            return;
        }

        var targetFolderId = ResolveDropFolderId(e.GetPosition(QuizTree));
        await workspace.MoveQuizByDragAsync(quizId, targetFolderId);
    }

    private Guid? ResolveDropFolderId(Point position) =>
        FindNodeAt(position) switch
        {
            FolderNodeViewModel folder => folder.Id,
            QuizNodeViewModel quiz => quiz.FolderId,
            _ => null
        };

    private ViewModelBase? FindNodeAt(Point position)
    {
        var hit = QuizTree.InputHitTest(position);
        for (var visual = hit as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TreeViewItem { DataContext: ViewModelBase node })
            {
                return node;
            }
        }

        return null;
    }

    private static bool TryGetDraggedQuizId(IDataTransfer? data, out Guid quizId)
    {
        quizId = default;
        if (data is null || !data.Contains(QuizIdFormat))
        {
            return false;
        }

        var raw = data.TryGetValue(QuizIdFormat);
        return Guid.TryParseExact(raw, "N", out quizId) || Guid.TryParse(raw, out quizId);
    }
}
