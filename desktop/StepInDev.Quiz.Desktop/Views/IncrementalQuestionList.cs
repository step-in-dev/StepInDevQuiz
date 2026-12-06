using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Realizes <see cref="QuizEditorViewModel.Questions"/> as a growing prefix so the editor
/// can use a plain <see cref="Avalonia.Controls.StackPanel"/> without building every card on first paint.
/// </summary>
internal sealed class IncrementalQuestionList
{
    public const int InitialBatchSize = 3;
    public const int BatchSize = 4;

    /// <summary>
    /// Background loading stops at this many cards; the rest are realized as the user scrolls,
    /// so switching quizzes never builds (or later tears down) a whole long quiz on the UI thread.
    /// </summary>
    public const int BackgroundPreloadLimit = 6;

    private ObservableCollection<QuestionEditorViewModel>? _source;
    private int _generation;
    private int? _scheduledGeneration;
    private bool _suspended;

    public event EventHandler? PreloadCompleted;

    public ObservableCollection<QuestionEditorViewModel> Items { get; } = [];

    public bool IsFullyLoaded => _source is null || Items.Count >= _source.Count;

    public bool IsPreloaded => _source is null || Items.Count >= PreloadTarget;

    private int PreloadTarget => _source is null ? 0 : Math.Min(BackgroundPreloadLimit, _source.Count);

    public void Attach(ObservableCollection<QuestionEditorViewModel>? source)
    {
        if (!ReferenceEquals(_source, source))
        {
            Unsubscribe(_source);
            _source = source;
            Subscribe(_source);
        }

        CancelPending();
        RebuildFromSource();
    }

    public void FlushTo(int count)
    {
        AppendUntil(count);
        if (IsPreloaded)
        {
            CancelPending();
        }
    }

    public void FlushAll() => FlushTo(_source?.Count ?? 0);

    public void FlushNext(int count) => FlushTo(Items.Count + count);

    public void Suspend()
    {
        _suspended = true;
        CancelPending();
    }

    public void Resume()
    {
        _suspended = false;
        ScheduleBackgroundLoad();
    }

    private void Subscribe(ObservableCollection<QuestionEditorViewModel>? source)
    {
        if (source is not null)
        {
            source.CollectionChanged += OnSourceCollectionChanged;
        }
    }

    private void Unsubscribe(ObservableCollection<QuestionEditorViewModel>? source)
    {
        if (source is not null)
        {
            source.CollectionChanged -= OnSourceCollectionChanged;
        }
    }

    private void RebuildFromSource()
    {
        Items.Clear();
        AppendUntil(InitialBatchSize);
        ScheduleBackgroundLoad();
    }

    private void AppendUntil(int count)
    {
        if (_source is null)
        {
            return;
        }

        var target = Math.Min(Math.Max(count, 0), _source.Count);
        while (Items.Count < target)
        {
            Items.Add(_source[Items.Count]);
        }
    }

    private void CancelPending() => _generation++;

    private void ScheduleBackgroundLoad()
    {
        if (_suspended || IsPreloaded || _scheduledGeneration == _generation)
        {
            return;
        }

        var generation = _generation;
        _scheduledGeneration = generation;
        Dispatcher.UIThread.Post(
            () =>
            {
                if (_scheduledGeneration == generation)
                {
                    _scheduledGeneration = null;
                }

                if (generation != _generation || _suspended || IsPreloaded)
                {
                    return;
                }

                FlushTo(Math.Min(Items.Count + BatchSize, PreloadTarget));
                if (!IsPreloaded)
                {
                    ScheduleBackgroundLoad();
                }
                else if (!IsFullyLoaded)
                {
                    PreloadCompleted?.Invoke(this, EventArgs.Empty);
                }
            },
            DispatcherPriority.Background);
    }

    private void OnSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                HandleAdd(e);
                break;
            case NotifyCollectionChangedAction.Remove:
                HandleRemove(e);
                break;
            case NotifyCollectionChangedAction.Move:
                HandleMove(e);
                break;
            case NotifyCollectionChangedAction.Replace:
                HandleReplace(e);
                break;
            case NotifyCollectionChangedAction.Reset:
                HandleReset();
                break;
        }
    }

    private void HandleReset()
    {
        CancelPending();
        RebuildFromSource();
    }

    private void HandleAdd(NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is null || e.NewStartingIndex < 0)
        {
            return;
        }

        for (var i = 0; i < e.NewItems.Count; i++)
        {
            var index = e.NewStartingIndex + i;
            var item = (QuestionEditorViewModel)e.NewItems[i]!;
            if (index < Items.Count)
            {
                Items.Insert(index, item);
                continue;
            }

            if (index == Items.Count)
            {
                Items.Add(item);
                continue;
            }

            ScheduleBackgroundLoad();
            return;
        }
    }

    private void HandleRemove(NotifyCollectionChangedEventArgs e)
    {
        if (e.OldStartingIndex < 0 || e.OldStartingIndex >= Items.Count)
        {
            return;
        }

        var removeCount = Math.Min(e.OldItems?.Count ?? 1, Items.Count - e.OldStartingIndex);
        for (var i = 0; i < removeCount; i++)
        {
            Items.RemoveAt(e.OldStartingIndex);
        }

        // Deleting realized cards can leave too few to scroll, and scrolling is what loads the rest.
        ScheduleBackgroundLoad();
    }

    private void HandleMove(NotifyCollectionChangedEventArgs e)
    {
        var oldIndex = e.OldStartingIndex;
        var newIndex = e.NewStartingIndex;
        if (oldIndex < 0 || newIndex < 0 || _source is null)
        {
            return;
        }

        if (oldIndex < Items.Count && newIndex < Items.Count)
        {
            Items.Move(oldIndex, newIndex);
            return;
        }

        if (oldIndex < Items.Count && newIndex >= Items.Count)
        {
            Items.RemoveAt(oldIndex);
            FlushTo(newIndex + 1);
            return;
        }

        if (oldIndex >= Items.Count && newIndex < Items.Count)
        {
            Items.Insert(newIndex, _source[newIndex]);
        }
    }

    private void HandleReplace(NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is null || e.NewStartingIndex < 0)
        {
            return;
        }

        for (var i = 0; i < e.NewItems.Count; i++)
        {
            var index = e.NewStartingIndex + i;
            if (index < Items.Count)
            {
                Items[index] = (QuestionEditorViewModel)e.NewItems[i]!;
            }
        }
    }
}
