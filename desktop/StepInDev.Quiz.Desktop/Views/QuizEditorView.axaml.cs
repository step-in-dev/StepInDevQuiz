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
    private QuizEditorViewModel? _subscribedEditor;
    private QuestionEditorViewModel? _imageDragOverQuestion;
    private bool _pastingTextFallback;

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

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_imageDragOverQuestion is not null)
        {
            _imageDragOverQuestion.IsImageDragOver = false;
            _imageDragOverQuestion = null;
        }

        if (_subscribedEditor is not null)
        {
            _subscribedEditor.QuestionAdded -= OnQuestionAdded;
            _subscribedEditor.QuestionMoved -= OnQuestionMoved;
            _subscribedEditor = null;
        }

        if (DataContext is QuizEditorViewModel editor)
        {
            _subscribedEditor = editor;
            editor.QuestionAdded += OnQuestionAdded;
            editor.QuestionMoved += OnQuestionMoved;
        }
    }

    private void OnQuestionAdded(object? sender, EventArgs e)
    {
        // Loaded priority: questions tab may have just become visible again after add/paste from Results.
        Dispatcher.UIThread.Post(() => FocusNewPrompt(allowRetry: true), DispatcherPriority.Loaded);
    }

    private void OnQuestionMoved(object? sender, QuestionEditorViewModel question)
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
