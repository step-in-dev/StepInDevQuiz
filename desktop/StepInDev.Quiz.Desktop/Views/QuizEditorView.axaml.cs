using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizEditorView : UserControl
{
    private readonly IncrementalQuestionList _incrementalQuestions = new();
    private readonly ChoiceReorderInteraction _choiceReorder = new();
    private readonly QuestionImageDragHighlight _imageDrag = new();
    private readonly QuestionRemovalAnimator _removal;
    private readonly QuestionListNavigator _navigator;

    private QuizEditorViewModel? _subscribedEditor;
    private ScrollViewer? _questionsScrollViewer;
    private bool _ensureScrollableScheduled;

    public QuizEditorView()
    {
        InitializeComponent();
        QuestionsList.ItemsSource = _incrementalQuestions.Items;
        _removal = new QuestionRemovalAnimator(
            requestFocus: () => Focus(),
            getDataContext: () => DataContext);
        _navigator = new QuestionListNavigator(QuestionsList, () => DataContext, _incrementalQuestions);
        QuestionsList.AttachedToVisualTree += OnQuestionsListAttached;
        QuestionsList.DetachedFromVisualTree += OnQuestionsListDetached;
        DataContextChanged += OnDataContextChanged;
        _incrementalQuestions.PreloadCompleted += OnIncrementalPreloadCompleted;
        QuestionsList.SizeChanged += OnQuestionsListSizeChanged;
        QuestionsList.PropertyChanged += OnQuestionsListPropertyChanged;
    }

    internal void FlushAllQuestionsForTests() => _incrementalQuestions.FlushAll();

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnQuestionFieldKeyDown(object? sender, KeyEventArgs e) =>
        QuestionFieldKeyboard.HandleKeyDown(sender, e);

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
            _subscribedEditor.QuestionsGenerated -= OnQuestionsGenerated;
            _subscribedEditor.HistoryApplied -= OnHistoryApplied;
            _subscribedEditor.PropertyChanged -= OnEditorPropertyChanged;
            _subscribedEditor.Questions.CollectionChanged -= OnQuestionsCollectionChanged;
            _subscribedEditor = null;
        }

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
            editor.QuestionsGenerated += OnQuestionsGenerated;
            editor.HistoryApplied += OnHistoryApplied;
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

    private void OnQuestionsScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_questionsScrollViewer is null || _incrementalQuestions.IsFullyLoaded)
        {
            return;
        }

        // Deletes, type switches or preview can shrink the list until it no longer scrolls.
        // Sizes here can be stale, so re-check after layout instead of flushing now.
        if (_questionsScrollViewer.Extent.Height <= _questionsScrollViewer.Viewport.Height)
        {
            ScheduleEnsureQuestionsListScrollable();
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

    private void OnIncrementalPreloadCompleted(object? sender, EventArgs e) =>
        EnsureQuestionsListScrollable();

    private void OnQuestionsListSizeChanged(object? sender, SizeChangedEventArgs e) =>
        ScheduleEnsureQuestionsListScrollable();

    private void OnQuestionsListPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
        {
            ScheduleEnsureQuestionsListScrollable();
        }
    }

    private void ScheduleEnsureQuestionsListScrollable()
    {
        if (!_ensureScrollableScheduled
            && _incrementalQuestions.IsPreloaded
            && !_incrementalQuestions.IsFullyLoaded
            && QuestionsList.IsVisible)
        {
            _ensureScrollableScheduled = true;
            Dispatcher.UIThread.Post(
                () =>
                {
                    _ensureScrollableScheduled = false;
                    EnsureQuestionsListScrollable();
                },
                DispatcherPriority.Background);
        }
    }

    /// <summary>
    /// On very tall screens the preloaded cards may fit without a scrollbar; keep realizing
    /// until the list scrolls, since scroll-driven loading never starts otherwise.
    /// </summary>
    private void EnsureQuestionsListScrollable()
    {
        // A hidden list is not laid out, so its extent and viewport are stale.
        if (!QuestionsList.IsEffectivelyVisible
            || !_incrementalQuestions.IsPreloaded
            || _incrementalQuestions.IsFullyLoaded)
        {
            return;
        }

        HookQuestionsScrollViewer();
        if (_questionsScrollViewer is null)
        {
            return;
        }

        // Layout below raises ScrollChanged; this pass already re-checks, so do not queue another.
        _ensureScrollableScheduled = true;
        try
        {
            QuestionsList.UpdateLayout();
            while (!_incrementalQuestions.IsFullyLoaded && !IsQuestionsListScrollable())
            {
                _incrementalQuestions.FlushNext(IncrementalQuestionList.BatchSize);
                QuestionsList.UpdateLayout();
            }
        }
        finally
        {
            _ensureScrollableScheduled = false;
        }
    }

    private bool IsQuestionsListScrollable() =>
        _questionsScrollViewer is not { Viewport.Height: > 0 } scrollViewer
        || scrollViewer.Extent.Height > scrollViewer.Viewport.Height;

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

    private void OnHistoryApplied(object? sender, EventArgs e)
    {
        _removal.CancelInFlight();
        _choiceReorder.Reset();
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

    private void OnQuestionRestored(object? sender, QuestionEditorViewModel question) =>
        _navigator.RevealAfterLayout(question);

    private void OnQuestionsGenerated(object? sender, QuestionEditorViewModel question) =>
        _navigator.RevealAfterLayout(question, flushAll: true);
}
