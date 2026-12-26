using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizRunsStripView : UserControl
{
    private const string DefaultHintText = "Название необязательно — новые попытки сразу попадут сюда.";
    private const string MoveHintText = "Название необязательно — текущая группа для новых попыток не изменится.";

    private readonly List<Control> _chipControls = [];
    private ObservableCollection<QuizRunChipViewModel>? _subscribedChips;
    private IReadOnlyList<Guid>? _pendingMoveAttemptIds;

    public QuizRunsStripView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        SyncChipsSubscription();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeChips();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        SyncChipsSubscription();
    }

    /// <summary>
    /// Opens the inline new-group flyout in move mode: submitting moves
    /// <paramref name="attemptIds"/> into the created group instead of
    /// starting an empty active group.
    /// </summary>
    internal void OpenNewRunFlyoutForMove(IReadOnlyList<Guid> attemptIds, string title)
    {
        ArgumentNullException.ThrowIfNull(attemptIds);
        if (!NewRunButton.IsAttachedToVisualTree())
        {
            return;
        }

        _pendingMoveAttemptIds = attemptIds;
        NewRunFlyoutTitle.Text = title;
        NewRunHintText.Text = MoveHintText;
        NewRunSubmitButton.Content = "Перенести";
        (NewRunButton.Flyout as Flyout)?.ShowAt(NewRunButton);
    }

    private void OnNewRunFlyoutOpened(object? sender, EventArgs e)
    {
        NewRunNameBox.Text = string.Empty;
        Dispatcher.UIThread.Post(() => NewRunNameBox.Focus());
    }

    private void OnNewRunFlyoutClosed(object? sender, EventArgs e)
    {
        _pendingMoveAttemptIds = null;
        NewRunFlyoutTitle.Text = "Новая группа";
        NewRunHintText.Text = DefaultHintText;
        NewRunSubmitButton.Content = "Создать";
    }

    private void OnNewRunNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SubmitNewRun();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideNewRunFlyout();
        }
    }

    private void OnCreateRunClick(object? sender, RoutedEventArgs e) => SubmitNewRun();

    private void OnCancelNewRunClick(object? sender, RoutedEventArgs e) => HideNewRunFlyout();

    private void HideNewRunFlyout() => (NewRunButton.Flyout as Flyout)?.Hide();

    private void SubmitNewRun()
    {
        var text = NewRunNameBox.Text;
        var pendingMoveIds = _pendingMoveAttemptIds;
        _pendingMoveAttemptIds = null;
        HideNewRunFlyout();
        if (DataContext is not IAttemptsPanelHost panel)
        {
            return;
        }

        if (pendingMoveIds is { Count: > 0 } ids)
        {
            _ = panel.MoveAttemptsToNewRunAsync(ids, text);
        }
        else
        {
            panel.StartNewRunCommand.Execute(text);
        }
    }

    private void SyncChipsSubscription()
    {
        var targetChips = (DataContext as IAttemptsPanelHost)?.RunsController.VisibleChips;
        if (ReferenceEquals(targetChips, _subscribedChips))
        {
            return;
        }

        UnsubscribeChips();
        if (targetChips is not null)
        {
            _subscribedChips = targetChips;
            _subscribedChips.CollectionChanged += OnVisibleChipsChanged;
        }

        RebuildChips();
    }

    private void UnsubscribeChips()
    {
        if (_subscribedChips is null)
        {
            return;
        }

        _subscribedChips.CollectionChanged -= OnVisibleChipsChanged;
        _subscribedChips = null;
    }

    private void OnVisibleChipsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add
            && e.NewItems is not null
            && e.NewStartingIndex >= 0
            && e.NewStartingIndex <= _chipControls.Count)
        {
            var insertAt = e.NewStartingIndex;
            foreach (var chip in e.NewItems.OfType<QuizRunChipViewModel>())
            {
                insertAt += InsertChipControl(insertAt, chip) ? 1 : 0;
            }

            return;
        }

        RebuildChips();
    }

    private void RebuildChips()
    {
        foreach (var existing in _chipControls)
        {
            RunChipsPanel.Children.Remove(existing);
        }

        _chipControls.Clear();
        if (_subscribedChips is null)
        {
            return;
        }

        foreach (var chip in _subscribedChips)
        {
            InsertChipControl(_chipControls.Count, chip);
        }
    }

    private bool InsertChipControl(int chipIndex, QuizRunChipViewModel chip)
    {
        if (!Resources.TryGetValue("RunChipTemplate", out var resource)
            || resource is not IDataTemplate template
            || template.Build(chip) is not Control control)
        {
            return false;
        }

        control.DataContext = chip;
        var baseIndex = RunChipsPanel.Children.IndexOf(NewRunButton) + 1;
        RunChipsPanel.Children.Insert(baseIndex + chipIndex, control);
        _chipControls.Insert(chipIndex, control);
        return true;
    }
}
