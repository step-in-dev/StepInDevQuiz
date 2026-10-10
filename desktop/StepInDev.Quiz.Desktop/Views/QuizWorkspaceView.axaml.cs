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

    private Point? _dragStart;
    private QuizNodeViewModel? _dragQuiz;
    private PointerPressedEventArgs? _dragPress;

    public QuizWorkspaceView()
    {
        InitializeComponent();
        QuizTree.SelectionMode = SelectionMode.Multiple;
        QuizTree.SelectionChanged += OnTreeSelectionChanged;
        QuizTree.AddHandler(InputElement.PointerPressedEvent, OnTreePointerPressed, handledEventsToo: true);
        QuizTree.AddHandler(InputElement.PointerMovedEvent, OnTreePointerMoved, handledEventsToo: true);
        QuizTree.AddHandler(InputElement.PointerReleasedEvent, OnTreePointerReleased, handledEventsToo: true);
        QuizTree.AddHandler(DragDrop.DragOverEvent, OnTreeDragOver);
        QuizTree.AddHandler(DragDrop.DropEvent, OnTreeDrop);
    }

    private void OnTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not QuizWorkspaceViewModel workspace)
        {
            return;
        }

        var selected = QuizTree.SelectedItems
            .OfType<ViewModelBase>()
            .ToList();
        workspace.SetSelectedNodes(selected);
    }

    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ClearDragState();

        if (!e.GetCurrentPoint(QuizTree).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var modifiers = e.KeyModifiers;
        if (modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Shift))
        {
            return;
        }

        if (FindNodeAt(e.GetPosition(QuizTree)) is not QuizNodeViewModel quiz)
        {
            return;
        }

        _dragStart = e.GetPosition(QuizTree);
        _dragQuiz = quiz;
        _dragPress = e;
    }

    private async void OnTreePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragStart is null || _dragQuiz is null || _dragPress is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(QuizTree).Properties.IsLeftButtonPressed)
        {
            ClearDragState();
            return;
        }

        var delta = e.GetPosition(QuizTree) - _dragStart.Value;
        if (Math.Abs(delta.X) < 4 && Math.Abs(delta.Y) < 4)
        {
            return;
        }

        var quiz = _dragQuiz;
        var press = _dragPress;
        ClearDragState();

        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(QuizIdFormat, quiz.Id.ToString("N")));
        await DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Move);
    }

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e) => ClearDragState();

    private void ClearDragState()
    {
        _dragStart = null;
        _dragQuiz = null;
        _dragPress = null;
    }

    private static void OnTreeDragOver(object? sender, DragEventArgs e)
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
        quizId = Guid.Empty;
        if (data is null || !data.Contains(QuizIdFormat))
        {
            return false;
        }

        var raw = data.TryGetValue(QuizIdFormat);
        return Guid.TryParseExact(raw, "N", out quizId) || Guid.TryParse(raw, out quizId);
    }
}
