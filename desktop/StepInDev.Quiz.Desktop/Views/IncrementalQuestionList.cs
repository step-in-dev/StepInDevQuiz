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
    public const int InitialBatchSize = 6;
    public const int BatchSize = 4;

    private ObservableCollection<QuestionEditorViewModel>? _source;
    private int _generation;
    private bool _suspended;
    private int _replaceFloor = -1;

    public ObservableCollection<QuestionEditorViewModel> Items { get; } = [];

    public bool IsFullyLoaded => _source is null || Items.Count >= _source.Count;

    /// <summary>
    /// Raised just before a source <see cref="NotifyCollectionChangedAction.Reset"/> clears
    /// realized items so the view can capture scroll offset.
    /// </summary>
    public event Action? ItemsAboutToReset;

    /// <summary>
    /// Raised after a reset-and-re-add has restored at least the previous realized count
    /// (or the whole source), still in the same dispatcher turn as the reset.
    /// </summary>
    public event Action? ItemsReplaced;

    public void Attach(ObservableCollection<QuestionEditorViewModel>? source)
    {
        if (!ReferenceEquals(_source, source))
        {
            Unsubscribe(_source);
            _source = source;
            Subscribe(_source);
        }

        _replaceFloor = -1;
        CancelPending();
        RebuildFromSource();
    }

    public void FlushTo(int count)
    {
        if (_replaceFloor >= 0)
        {
            CompleteReplace();
        }

        AppendUntil(count);
        if (IsFullyLoaded)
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
        if (_suspended || IsFullyLoaded)
        {
            return;
        }

        var generation = _generation;
        Dispatcher.UIThread.Post(
            () =>
            {
                if (generation != _generation || _suspended || IsFullyLoaded)
                {
                    return;
                }

                FlushNext(BatchSize);
                if (!IsFullyLoaded)
                {
                    ScheduleBackgroundLoad();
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
        ItemsAboutToReset?.Invoke();
        var floor = Items.Count;
        CancelPending();
        Items.Clear();
        _replaceFloor = floor;

        if (_source is { Count: > 0 })
        {
            CompleteReplace();
            return;
        }

        var generation = _generation;
        Dispatcher.UIThread.Post(
            () =>
            {
                if (generation != _generation)
                {
                    return;
                }

                CompleteReplace();
            },
            DispatcherPriority.Normal);
    }

    private void CompleteReplace()
    {
        if (_replaceFloor < 0)
        {
            return;
        }

        AppendUntil(_replaceFloor);
        _replaceFloor = -1;
        ItemsReplaced?.Invoke();
        ScheduleBackgroundLoad();
    }

    private void HandleAdd(NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is null || e.NewStartingIndex < 0)
        {
            return;
        }

        var replaceLimit = _replaceFloor >= 0
            ? Math.Max(_replaceFloor, InitialBatchSize)
            : -1;
        for (var i = 0; i < e.NewItems.Count; i++)
        {
            var index = e.NewStartingIndex + i;
            var item = (QuestionEditorViewModel)e.NewItems[i]!;
            if (index < Items.Count)
            {
                Items.Insert(index, item);
                continue;
            }

            if (index != Items.Count)
            {
                ScheduleBackgroundLoad();
                return;
            }

            if (replaceLimit >= 0 && Items.Count >= replaceLimit)
            {
                ScheduleBackgroundLoad();
                return;
            }

            Items.Add(item);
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
