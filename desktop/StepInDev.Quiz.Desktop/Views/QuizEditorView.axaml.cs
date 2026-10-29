using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizEditorView : UserControl
{
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan CollapseDuration = TimeSpan.FromMilliseconds(150);
    private const int FadeSteps = 6;
    private const int CollapseSteps = 8;
    private const double ChoiceDragThreshold = 4;

    private static readonly DataFormat<string> ChoiceIdFormat =
        DataFormat.CreateStringApplicationFormat("x-stepindev-choice-id");

    private QuizEditorViewModel? _subscribedEditor;
    private QuestionEditorViewModel? _imageDragOverQuestion;
    private bool _pastingTextFallback;
    private readonly HashSet<QuestionEditorViewModel> _removingQuestions = [];
    private CancellationTokenSource? _removalCts;

    private Point? _choiceDragStart;
    private ChoiceEditorViewModel? _choiceDragCandidate;
    private PointerPressedEventArgs? _choiceDragPress;
    private IPointer? _choiceDragPointer;
    private ChoiceEditorViewModel? _activeDragChoice;
    private Border? _draggingChoiceRow;
    private Border? _dropIndicatorSlot;
    private int? _dropInsertIndex;
    private ItemsControl? _choiceListHitTestSuppressed;

    public QuizEditorView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnQuestionFieldKeyDown(object? sender, KeyEventArgs e) =>
        QuestionFieldKeyboard.KeepArrowKeysInField(e);

    private async void OnPromptPastingFromClipboard(object? sender, RoutedEventArgs e)
    {
        if (_pastingTextFallback
            || sender is not TextBox { DataContext: QuestionEditorViewModel question } box
            || TopLevel.GetTopLevel(box)?.Clipboard is not { } clipboard)
        {
            return;
        }

        e.Handled = true;

        IAsyncDataTransfer? data = null;
        Bitmap? bitmap = null;
        var choseImage = false;
        try
        {
            data = await clipboard.TryGetDataAsync();
            if (data is null)
            {
                PasteTextFallback(box);
                return;
            }

            var imagePath = PromptPaste.TryGetImagePath(await data.TryGetFilesAsync());
            var text = await data.TryGetTextAsync();
            var hasBitmap = data.Contains(DataFormat.Bitmap);
            var kind = PromptPaste.Choose(imagePath, text, hasBitmap);

            switch (kind)
            {
                case PromptPasteKind.ImageFile:
                    choseImage = true;
                    await question.SetImageFromFileAsync(imagePath!);
                    return;
                case PromptPasteKind.Bitmap:
                    choseImage = true;
                    bitmap = await data.TryGetBitmapAsync();
                    if (bitmap is null)
                    {
                        return;
                    }

                    await question.SetImageFromBitmapAsync(bitmap);
                    return;
                default:
                    PasteTextFallback(box);
                    return;
            }
        }
        catch (Exception)
        {
            // Image attach already decided — do not also insert clipboard text.
            // Clipboard-read failures before that decision still fall back to text paste.
            if (!choseImage)
            {
                PasteTextFallback(box);
            }
        }
        finally
        {
            bitmap?.Dispose();
            data?.Dispose();
        }
    }

    private void PasteTextFallback(TextBox box)
    {
        _pastingTextFallback = true;
        try
        {
            box.Paste();
        }
        finally
        {
            _pastingTextFallback = false;
        }
    }

    private void OnChoiceHandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control handle
            || handle.DataContext is not ChoiceEditorViewModel choice
            || !e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)
        {
            return;
        }

        ClearChoiceDragCandidate();
        _choiceDragStart = e.GetPosition(handle);
        _choiceDragCandidate = choice;
        _choiceDragPress = e;
        _choiceDragPointer = e.Pointer;
        // Capture so PointerMoved still fires after leaving the small handle before the threshold.
        e.Pointer.Capture(handle);
    }

    private async void OnChoiceHandlePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_choiceDragStart is null
            || _choiceDragCandidate is null
            || _choiceDragPress is null
            || sender is not Control handle)
        {
            return;
        }

        if (!e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)
        {
            ClearChoiceDragCandidate();
            return;
        }

        var delta = e.GetPosition(handle) - _choiceDragStart.Value;
        if (Math.Abs(delta.X) < ChoiceDragThreshold && Math.Abs(delta.Y) < ChoiceDragThreshold)
        {
            return;
        }

        var choice = _choiceDragCandidate;
        var press = _choiceDragPress;
        ClearChoiceDragCandidate();

        var row = FindChoiceRow(handle);
        if (row is not null)
        {
            row.Classes.Add("dragging");
            _draggingChoiceRow = row;
        }

        _activeDragChoice = choice;
        // Let the drop host receive DragOver/Drop over TextBox/Radio chrome (Avalonia GetTarget).
        SuppressChoiceListHitTesting(handle);
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(ChoiceIdFormat, choice.Id.ToString("N")));
        try
        {
            await DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Move);
        }
        finally
        {
            EndChoiceDrag();
        }
    }

    private void OnChoiceHandlePointerReleased(object? sender, PointerReleasedEventArgs e) =>
        ClearChoiceDragCandidate();

    private void OnChoiceListDragOver(object? sender, DragEventArgs e)
    {
        // Only claim choice reorders — leave file/image drops for question-card handlers.
        if (!IsChoiceDrag(e.DataTransfer) || _activeDragChoice is null)
        {
            return;
        }

        e.Handled = true;

        if (sender is not Border host
            || !host.Classes.Contains("choice-drop-host")
            || host.DataContext is not QuestionEditorViewModel question
            || !ReferenceEquals(question, _activeDragChoice.Question)
            || !TryResolveInsertIndex(host, e.GetPosition(host), question, out var insertIndex))
        {
            e.DragEffects = DragDropEffects.None;
            ClearDropIndicator();
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        // One insert index → one indicator (always "above" that index, or below last).
        ShowDropIndicator(host, question, insertIndex);
    }

    private void OnChoiceListDragLeave(object? sender, DragEventArgs e)
    {
        if (!IsChoiceDrag(e.DataTransfer))
        {
            return;
        }

        e.Handled = true;

        if (sender is not Border host || !host.Classes.Contains("choice-drop-host"))
        {
            return;
        }

        var position = e.GetPosition(host);
        if (position.X >= 0
            && position.Y >= 0
            && position.X <= host.Bounds.Width
            && position.Y <= host.Bounds.Height)
        {
            return;
        }

        ClearDropIndicator();
    }

    private void OnChoiceListDrop(object? sender, DragEventArgs e)
    {
        if (!IsChoiceDrag(e.DataTransfer) || _activeDragChoice is null)
        {
            return;
        }

        e.Handled = true;

        if (sender is not Border host
            || !host.Classes.Contains("choice-drop-host")
            || host.DataContext is not QuestionEditorViewModel question
            || !ReferenceEquals(question, _activeDragChoice.Question))
        {
            ClearDropIndicator();
            return;
        }

        var insertIndex = _dropInsertIndex
            ?? (TryResolveInsertIndex(host, e.GetPosition(host), question, out var resolved)
                ? resolved
                : -1);
        if (insertIndex >= 0)
        {
            question.MoveChoice(_activeDragChoice, insertIndex);
        }

        ClearDropIndicator();
    }

    private void ClearChoiceDragCandidate()
    {
        _choiceDragPointer?.Capture(null);
        _choiceDragPointer = null;
        _choiceDragStart = null;
        _choiceDragCandidate = null;
        _choiceDragPress = null;
    }

    private void EndChoiceDrag()
    {
        _activeDragChoice = null;
        if (_draggingChoiceRow is not null)
        {
            _draggingChoiceRow.Classes.Remove("dragging");
            _draggingChoiceRow = null;
        }

        RestoreChoiceListHitTesting();
        ClearDropIndicator();
    }

    private void SuppressChoiceListHitTesting(Visual origin)
    {
        RestoreChoiceListHitTesting();
        var list = FindChoicesList(origin);
        if (list is null)
        {
            return;
        }

        list.IsHitTestVisible = false;
        _choiceListHitTestSuppressed = list;
    }

    private void RestoreChoiceListHitTesting()
    {
        if (_choiceListHitTestSuppressed is null)
        {
            return;
        }

        _choiceListHitTestSuppressed.IsHitTestVisible = true;
        _choiceListHitTestSuppressed = null;
    }

    private void ShowDropIndicator(Visual origin, QuestionEditorViewModel question, int insertIndex)
    {
        insertIndex = Math.Clamp(insertIndex, 0, question.Choices.Count);
        if (_dropInsertIndex == insertIndex && _dropIndicatorSlot is not null)
        {
            return;
        }

        // Canonical line: above Choices[insertIndex], or below the last choice when appending.
        Border? slot;
        bool below;
        if (insertIndex >= question.Choices.Count)
        {
            slot = FindChoiceSlot(origin, question.Choices[^1]);
            below = true;
        }
        else
        {
            slot = FindChoiceSlot(origin, question.Choices[insertIndex]);
            below = false;
        }

        if (slot is null)
        {
            return;
        }

        SetDropIndicator(slot, below);
        _dropInsertIndex = insertIndex;
    }

    private void SetDropIndicator(Border slot, bool below)
    {
        if (!ReferenceEquals(_dropIndicatorSlot, slot))
        {
            ClearDropIndicatorVisual();
            _dropIndicatorSlot = slot;
        }

        slot.Classes.Set("dropAbove", !below);
        slot.Classes.Set("dropBelow", below);
        ApplyDropIndicatorVisibility(slot, below);
    }

    private void ClearDropIndicator()
    {
        ClearDropIndicatorVisual();
        _dropInsertIndex = null;
    }

    private void ClearDropIndicatorVisual()
    {
        if (_dropIndicatorSlot is null)
        {
            return;
        }

        _dropIndicatorSlot.Classes.Set("dropAbove", false);
        _dropIndicatorSlot.Classes.Set("dropBelow", false);
        ApplyDropIndicatorVisibility(_dropIndicatorSlot, below: null);
        _dropIndicatorSlot = null;
    }

    private static void ApplyDropIndicatorVisibility(Border slot, bool? below)
    {
        if (slot.Child is not Panel content)
        {
            return;
        }

        foreach (var child in content.Children.OfType<Border>())
        {
            if (child.Classes.Contains("above"))
            {
                child.IsVisible = below == false;
            }
            else if (child.Classes.Contains("below"))
            {
                child.IsVisible = below == true;
            }
        }
    }

    private static bool TryResolveInsertIndex(
        Border host,
        Point positionInHost,
        QuestionEditorViewModel question,
        out int insertIndex)
    {
        insertIndex = 0;
        var slots = host.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("choice-slot"))
            .Select(slot =>
            {
                var origin = slot.TranslatePoint(default, host) ?? default;
                return (
                    Slot: slot,
                    Bounds: new Rect(origin, slot.Bounds.Size),
                    Choice: slot.DataContext as ChoiceEditorViewModel);
            })
            .Where(entry => entry.Choice is not null)
            .OrderBy(entry => entry.Bounds.Y)
            .ToList();

        if (slots.Count == 0)
        {
            return false;
        }

        foreach (var (_, bounds, choice) in slots)
        {
            var index = question.Choices.IndexOf(choice!);
            if (index < 0)
            {
                continue;
            }

            if (positionInHost.Y < bounds.Y)
            {
                insertIndex = index;
                return true;
            }

            if (positionInHost.Y < bounds.Bottom)
            {
                insertIndex = positionInHost.Y >= bounds.Y + bounds.Height / 2
                    ? index + 1
                    : index;
                return true;
            }
        }

        insertIndex = question.Choices.Count;
        return true;
    }

    private static bool IsChoiceDrag(IDataTransfer? data) =>
        data is not null && data.Contains(ChoiceIdFormat);

    private static Border? FindChoiceRow(Visual from) =>
        from.GetVisualAncestors()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("choice-row"));

    private static Border? FindChoiceSlot(Visual origin, ChoiceEditorViewModel choice) =>
        FindChoicesList(origin)?
            .GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border =>
                border.Classes.Contains("choice-slot")
                && ReferenceEquals(border.DataContext, choice));

    private static ItemsControl? FindChoicesList(Visual from)
    {
        if (from is Border host
            && host.Classes.Contains("choice-drop-host")
            && host.Child is ItemsControl hosted
            && hosted.DataContext is QuestionEditorViewModel hostedQuestion
            && ReferenceEquals(hosted.ItemsSource, hostedQuestion.Choices))
        {
            return hosted;
        }

        for (Visual? current = from; current is not null; current = current.GetVisualParent())
        {
            if (current is ItemsControl items
                && items.DataContext is QuestionEditorViewModel question
                && ReferenceEquals(items.ItemsSource, question.Choices))
            {
                return items;
            }
        }

        return null;
    }

    private void OnQuestionImageDragOver(object? sender, DragEventArgs e)
    {
        if (sender is not Control control
            || control.DataContext is not QuestionEditorViewModel question)
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (HasImageFile(e))
        {
            e.DragEffects = DragDropEffects.Copy;
            SetImageDragOver(question);
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
            ClearImageDragOver(question);
        }

        e.Handled = true;
    }

    private void OnQuestionImageDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Control { DataContext: QuestionEditorViewModel question })
        {
            ClearImageDragOver(question);
        }

        e.Handled = true;
    }

    private void OnQuestionImageDrop(object? sender, DragEventArgs e)
    {
        if (sender is not Control control
            || control.DataContext is not QuestionEditorViewModel question)
        {
            return;
        }

        ClearImageDragOver(question);

        var path = TryGetImagePath(e);
        if (path is null)
        {
            return;
        }

        e.Handled = true;
        _ = question.SetImageFromFileAsync(path);
    }

    private void SetImageDragOver(QuestionEditorViewModel question)
    {
        if (ReferenceEquals(_imageDragOverQuestion, question))
        {
            return;
        }

        if (_imageDragOverQuestion is not null)
        {
            _imageDragOverQuestion.IsImageDragOver = false;
        }

        question.IsImageDragOver = true;
        _imageDragOverQuestion = question;
    }

    private void ClearImageDragOver(QuestionEditorViewModel question)
    {
        question.IsImageDragOver = false;
        if (ReferenceEquals(_imageDragOverQuestion, question))
        {
            _imageDragOverQuestion = null;
        }
    }

    private static bool HasImageFile(DragEventArgs e) => TryGetImagePath(e) is not null;

    private static string? TryGetImagePath(DragEventArgs e)
    {
        if (e.DataTransfer is null || !e.DataTransfer.Contains(DataFormat.File))
        {
            return null;
        }

        return PromptPaste.TryGetImagePath(e.DataTransfer.TryGetFiles());
    }

    private async void OnRemoveQuestionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: QuestionEditorViewModel question }
            || DataContext is not QuizEditorViewModel editor
            || !_removingQuestions.Add(question))
        {
            return;
        }

        e.Handled = true;

        var cts = new CancellationTokenSource();
        var previousCts = _removalCts;
        _removalCts = cts;
        // Owner disposes; only cancel so an in-flight handler can finish its finally.
        if (previousCts is not null)
        {
            await previousCts.CancelAsync();
        }

        var container = QuestionsList.ContainerFromItem(question) as Control;
        var card = container is null ? null : FindQuestionCard(container);
        var removed = false;

        try
        {
            if (card is not null && container is not null)
            {
                card.IsHitTestVisible = false;
                QuestionsList.UpdateLayout();
                var height = Math.Max(container.Bounds.Height, 1);

                await FadeOutAsync(card, cts.Token);
                await CollapseAsync(container, height, cts.Token);
            }

            if (cts.IsCancellationRequested
                || !ReferenceEquals(DataContext, editor)
                || !editor.Questions.Contains(question))
            {
                return;
            }

            editor.RemoveQuestionCommand.Execute(question);
            removed = !editor.Questions.Contains(question);
        }
        catch (OperationCanceledException)
        {
            // Undo, list rebuild, or editor swap cancelled the in-flight delete.
        }
        finally
        {
            if (ReferenceEquals(_removalCts, cts))
            {
                _removalCts = null;
            }

            cts.Dispose();
            ResetRemovalVisuals(card, container);
            _removingQuestions.Remove(question);
            if (removed || ReferenceEquals(DataContext, editor))
            {
                Focus();
            }
        }
    }

    private static async Task FadeOutAsync(Control card, CancellationToken cancellationToken)
    {
        var stepDelay = FadeOutDuration / FadeSteps;
        for (var step = 1; step <= FadeSteps; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            card.Opacity = 1.0 - (step / (double)FadeSteps);
            await Task.Delay(stepDelay, cancellationToken);
        }
    }

    private static async Task CollapseAsync(
        Control container,
        double height,
        CancellationToken cancellationToken)
    {
        container.ClipToBounds = true;
        var stepDelay = CollapseDuration / CollapseSteps;
        for (var step = 1; step <= CollapseSteps; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Ease-out cubic: 1 - (1-t)^3
            var t = step / (double)CollapseSteps;
            var eased = 1.0 - Math.Pow(1.0 - t, 3);
            container.MaxHeight = height * (1.0 - eased);
            await Task.Delay(stepDelay, cancellationToken);
        }

        container.MaxHeight = 0;
    }

    private static void ResetRemovalVisuals(Border? card, Control? container)
    {
        if (card is not null)
        {
            card.ClearValue(OpacityProperty);
            card.ClearValue(IsHitTestVisibleProperty);
        }

        if (container is not null)
        {
            container.ClearValue(MaxHeightProperty);
            container.ClearValue(ClipToBoundsProperty);
        }
    }

    private void CancelInFlightRemoval()
    {
        if (_removalCts is { } cts)
        {
            _ = cts.CancelAsync();
        }

        _removingQuestions.Clear();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_imageDragOverQuestion is not null)
        {
            _imageDragOverQuestion.IsImageDragOver = false;
            _imageDragOverQuestion = null;
        }

        ClearChoiceDragCandidate();
        EndChoiceDrag();
        CancelInFlightRemoval();

        if (_subscribedEditor is not null)
        {
            _subscribedEditor.QuestionAdded -= OnQuestionAdded;
            _subscribedEditor.QuestionMoved -= OnQuestionMoved;
            _subscribedEditor.QuestionRestored -= OnQuestionRestored;
            _subscribedEditor.Questions.CollectionChanged -= OnQuestionsCollectionChanged;
            _subscribedEditor = null;
        }

        if (DataContext is QuizEditorViewModel editor)
        {
            _subscribedEditor = editor;
            editor.QuestionAdded += OnQuestionAdded;
            editor.QuestionMoved += OnQuestionMoved;
            editor.QuestionRestored += OnQuestionRestored;
            editor.Questions.CollectionChanged += OnQuestionsCollectionChanged;
        }
    }

    private void OnQuestionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            CancelInFlightRemoval();
            return;
        }

        if (e.OldItems is null || _removingQuestions.Count == 0)
        {
            return;
        }

        foreach (var item in e.OldItems)
        {
            if (item is QuestionEditorViewModel question && _removingQuestions.Contains(question))
            {
                CancelInFlightRemoval();
                return;
            }
        }
    }

    private void OnQuestionAdded(object? sender, EventArgs e)
    {
        // Loaded priority: questions tab may have just become visible again after add/paste from Results.
        Dispatcher.UIThread.Post(() => FocusNewPrompt(allowRetry: true), DispatcherPriority.Loaded);
    }

    private void OnQuestionMoved(object? sender, QuestionEditorViewModel question) =>
        RevealQuestionAfterLayout(question);

    private void OnQuestionRestored(object? sender, QuestionEditorViewModel question) =>
        RevealQuestionAfterLayout(question);

    private void RevealQuestionAfterLayout(QuestionEditorViewModel question)
    {
        // Settle before the first paint — a Loaded post would run after the reordered list
        // is already laid out and painted at the old scroll offset.
        QuestionsList.UpdateLayout();
        RevealQuestionCard(question);
    }

    private void FocusNewPrompt(bool allowRetry)
    {
        var index = QuestionsList.ItemCount - 1;
        if (index < 0)
        {
            return;
        }

        var container = TryScrollToContainer(index);
        if (container is null)
        {
            // Container may not exist until after the first layout pass when switching tabs.
            if (allowRetry)
            {
                Dispatcher.UIThread.Post(() => FocusNewPrompt(allowRetry: false), DispatcherPriority.Loaded);
            }

            return;
        }

        var prompt = container.GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault(box => box.Name == "PromptBox");
        if (prompt is null)
        {
            return;
        }

        prompt.BringIntoView();
        prompt.Focus();
    }

    private void RevealQuestionCard(QuestionEditorViewModel question)
    {
        if (DataContext is not QuizEditorViewModel editor)
        {
            return;
        }

        var index = editor.Questions.IndexOf(question);
        if (index < 0)
        {
            return;
        }

        var scrollViewer = QuestionsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scrollViewer is null)
        {
            return;
        }

        var container = TryScrollToContainer(index);
        if (container is null)
        {
            return;
        }

        // Pin, re-layout, pin again — absorbs ScrollIntoView / anchoring drift before the first paint.
        for (var pass = 0; pass < 3; pass++)
        {
            var card = FindQuestionCard(container);
            if (card is null || !PinQuestionCardTop(card, scrollViewer))
            {
                return;
            }

            scrollViewer.UpdateLayout();
            container = QuestionsList.ContainerFromIndex(index);
            if (container is null)
            {
                return;
            }
        }
    }

    private static Border? FindQuestionCard(Control container) =>
        container.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));

    /// <returns>True when the scroll offset changed and another layout pass may be needed.</returns>
    private static bool PinQuestionCardTop(Border card, ScrollViewer scrollViewer)
    {
        var topInViewport = card.TranslatePoint(new Point(0, 0), scrollViewer);
        if (topInViewport is null)
        {
            return false;
        }

        var maxOffsetY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        var targetY = Math.Clamp(scrollViewer.Offset.Y + topInViewport.Value.Y, 0, maxOffsetY);
        if (Math.Abs(scrollViewer.Offset.Y - targetY) < 0.5)
        {
            return false;
        }

        scrollViewer.Offset = scrollViewer.Offset.WithY(targetY);
        return true;
    }

    private Control? TryScrollToContainer(int index)
    {
        var container = QuestionsList.ContainerFromIndex(index);
        if (container is not null)
        {
            return container;
        }

        // Materialize only when needed — unconditional ScrollIntoView after Move can overshoot
        // using index × averageHeight while realized positions are unstable.
        QuestionsList.ScrollIntoView(index);
        return QuestionsList.ContainerFromIndex(index);
    }
}
