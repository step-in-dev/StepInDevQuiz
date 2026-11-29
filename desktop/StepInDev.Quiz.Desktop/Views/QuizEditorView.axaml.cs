using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizEditorView : UserControl
{
    private readonly IncrementalQuestionList _incrementalQuestions = new();
    private readonly ChoiceReorderInteraction _choiceReorder = new();
    private readonly PromptClipboardPaste _promptPaste = new();
    private readonly QuestionImageDragHighlight _imageDrag = new();
    private readonly QuestionRemovalAnimator _removal;
    private readonly QuestionListNavigator _navigator;

    private QuizEditorViewModel? _subscribedEditor;
    private ScrollViewer? _questionsScrollViewer;
    private Vector _offsetBeforeReplace;
    private bool _restoreOffsetAfterReplace;

    public QuizEditorView()
    {
        InitializeComponent();
        QuestionsList.ItemsSource = _incrementalQuestions.Items;
        _removal = new QuestionRemovalAnimator(
            requestFocus: () => Focus(),
            getDataContext: () => DataContext);
        _navigator = new QuestionListNavigator(QuestionsList, () => DataContext, _incrementalQuestions);
        _incrementalQuestions.ItemsAboutToReset += OnIncrementalItemsAboutToReset;
        _incrementalQuestions.ItemsReplaced += OnIncrementalItemsReplaced;
        QuestionsList.AttachedToVisualTree += OnQuestionsListAttached;
        QuestionsList.DetachedFromVisualTree += OnQuestionsListDetached;
        DataContextChanged += OnDataContextChanged;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnQuestionFieldKeyDown(object? sender, KeyEventArgs e) =>
        QuestionFieldKeyboard.KeepArrowKeysInField(e);

    private async void OnPromptPastingFromClipboard(object? sender, RoutedEventArgs e) =>
        await _promptPaste.HandleAsync(sender, e);

    private void OnChoiceHandlePointerPressed(object? sender, PointerPressedEventArgs e) =>
        _choiceReorder.OnHandlePointerPressed(sender, e);

    private void OnChoiceHandlePointerMoved(object? sender, PointerEventArgs e) =>
        _choiceReorder.OnHandlePointerMoved(sender, e);

    private void OnChoiceHandlePointerReleased(object? sender, PointerReleasedEventArgs e) =>
        _choiceReorder.OnHandlePointerReleased(sender, e);

    private void OnChoiceListDragOver(object? sender, DragEventArgs e) =>
        _choiceReorder.OnListDragOver(sender, e);

    private void OnChoiceListDragLeave(object? sender, DragEventArgs e) =>
        _choiceReorder.OnListDragLeave(sender, e);

    private void OnChoiceListDrop(object? sender, DragEventArgs e) =>
        _choiceReorder.OnListDrop(sender, e);

    private void OnQuestionImageDragOver(object? sender, DragEventArgs e)
    {
        if (sender is not Control control
            || control.DataContext is not QuestionEditorViewModel question)
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (QuestionImageDragHighlight.HasImageFile(e))
        {
            e.DragEffects = DragDropEffects.Copy;
            _imageDrag.Set(question);
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
            _imageDrag.Clear(question);
        }

        e.Handled = true;
    }

    private void OnQuestionImageDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Control { DataContext: QuestionEditorViewModel question })
        {
            _imageDrag.Clear(question);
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

        _imageDrag.Clear(question);

        var path = QuestionImageDragHighlight.TryGetImagePath(e);
        if (path is null)
        {
            return;
        }

        e.Handled = true;
        _ = question.SetImageFromFileAsync(path);
    }

    private async void OnRemoveQuestionClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not QuizEditorViewModel editor)
        {
            return;
        }

        await _removal.OnRemoveClickAsync(sender, e, editor, QuestionsList);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        _imageDrag.Reset();
        _choiceReorder.Reset();
        _removal.CancelInFlight();

        if (_subscribedEditor is not null)
        {
            _subscribedEditor.QuestionAdded -= OnQuestionAdded;
            _subscribedEditor.QuestionMoved -= OnQuestionMoved;
            _subscribedEditor.QuestionRestored -= OnQuestionRestored;
            _subscribedEditor.PropertyChanged -= OnEditorPropertyChanged;
            _subscribedEditor.Questions.CollectionChanged -= OnQuestionsCollectionChanged;
            _subscribedEditor = null;
        }

        _restoreOffsetAfterReplace = false;
        var editor = DataContext as QuizEditorViewModel;
        _incrementalQuestions.Attach(editor?.Questions);
        HookQuestionsScrollViewer();
        ResetQuestionsScroll();

        if (editor is not null)
        {
            _subscribedEditor = editor;
            editor.QuestionAdded += OnQuestionAdded;
            editor.QuestionMoved += OnQuestionMoved;
            editor.QuestionRestored += OnQuestionRestored;
            editor.PropertyChanged += OnEditorPropertyChanged;
            editor.Questions.CollectionChanged += OnQuestionsCollectionChanged;
        }
    }

    private void OnQuestionsListAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        HookQuestionsScrollViewer();
        _incrementalQuestions.Resume();
    }

    private void OnQuestionsListDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        UnhookQuestionsScrollViewer();
        _incrementalQuestions.Suspend();
    }

    private void HookQuestionsScrollViewer()
    {
        var scrollViewer = QuestionsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (ReferenceEquals(scrollViewer, _questionsScrollViewer))
        {
            return;
        }

        UnhookQuestionsScrollViewer();
        _questionsScrollViewer = scrollViewer;
        if (_questionsScrollViewer is not null)
        {
            _questionsScrollViewer.ScrollChanged += OnQuestionsScrollChanged;
        }
    }

    private void UnhookQuestionsScrollViewer()
    {
        if (_questionsScrollViewer is not null)
        {
            _questionsScrollViewer.ScrollChanged -= OnQuestionsScrollChanged;
            _questionsScrollViewer = null;
        }
    }

    private void ResetQuestionsScroll()
    {
        HookQuestionsScrollViewer();
        if (_questionsScrollViewer is not null)
        {
            _questionsScrollViewer.Offset = default;
        }
    }

    private void OnIncrementalItemsAboutToReset()
    {
        HookQuestionsScrollViewer();
        if (_questionsScrollViewer is null)
        {
            _restoreOffsetAfterReplace = false;
            return;
        }

        _offsetBeforeReplace = _questionsScrollViewer.Offset;
        _restoreOffsetAfterReplace = true;
    }

    private void OnIncrementalItemsReplaced()
    {
        if (!_restoreOffsetAfterReplace)
        {
            return;
        }

        _restoreOffsetAfterReplace = false;
        HookQuestionsScrollViewer();
        if (_questionsScrollViewer is null)
        {
            return;
        }

        QuestionsList.UpdateLayout();
        _questionsScrollViewer.Offset = _offsetBeforeReplace;
    }

    private void OnQuestionsScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_questionsScrollViewer is null || _incrementalQuestions.IsFullyLoaded)
        {
            return;
        }

        // Layout at offset 0 also raises ScrollChanged. Extent <= 2×viewport is the first
        // screen, not "near the bottom" — only prefetch after the user has scrolled.
        if (_questionsScrollViewer.Offset.Y <= 0)
        {
            return;
        }

        var viewportHeight = Math.Max(_questionsScrollViewer.Viewport.Height, 1);
        var distanceToBottom = _questionsScrollViewer.Extent.Height
            - (_questionsScrollViewer.Offset.Y + _questionsScrollViewer.Viewport.Height);
        if (distanceToBottom <= viewportHeight)
        {
            _incrementalQuestions.FlushNext(IncrementalQuestionList.BatchSize * 2);
        }
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(QuizEditorViewModel.ModeText)
            or nameof(QuizEditorViewModel.TimeLimitText)
            or nameof(QuizEditorViewModel.IsControlMode)
            or nameof(QuizEditorViewModel.IsPracticeMode))
        {
            TakingSettingsStrip.InvalidateMeasure();
        }
    }

    private void OnQuestionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            _removal.CancelInFlight();
            return;
        }

        if (e.OldItems is null || _removal.RemovingCount == 0)
        {
            return;
        }

        foreach (var item in e.OldItems)
        {
            if (item is QuestionEditorViewModel question && _removal.IsRemoving(question))
            {
                _removal.CancelInFlight();
                return;
            }
        }
    }

    private void OnQuestionAdded(object? sender, EventArgs e) =>
        _navigator.OnQuestionAdded();

    private void OnQuestionMoved(object? sender, QuestionEditorViewModel question) =>
        _navigator.RevealAfterLayout(question);

    private void OnQuestionRestored(object? sender, QuestionEditorViewModel question)
    {
        _restoreOffsetAfterReplace = false;
        _navigator.RevealAfterLayout(question);
    }
}
