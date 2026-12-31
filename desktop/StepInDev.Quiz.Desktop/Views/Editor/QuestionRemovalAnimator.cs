using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Fade/collapse animation when removing a question card from the editor list.
/// </summary>
internal sealed class QuestionRemovalAnimator
{
    private static readonly TimeSpan DefaultFadeOutDuration = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan DefaultCollapseDuration = TimeSpan.FromMilliseconds(150);
    private static TimeSpan s_fadeOutDuration = DefaultFadeOutDuration;
    private static TimeSpan s_collapseDuration = DefaultCollapseDuration;
    private const int FadeSteps = 6;
    private const int CollapseSteps = 8;

    internal static IDisposable OverrideDurationsForTests(TimeSpan fadeOut, TimeSpan collapse)
    {
        var previousFade = s_fadeOutDuration;
        var previousCollapse = s_collapseDuration;
        SetDurations(fadeOut, collapse);
        return new DurationRestore(previousFade, previousCollapse);
    }

    private static void SetDurations(TimeSpan fadeOut, TimeSpan collapse)
    {
        s_fadeOutDuration = fadeOut;
        s_collapseDuration = collapse;
    }

    private readonly Action _requestFocus;
    private readonly Func<object?> _getDataContext;
    private readonly HashSet<QuestionEditorViewModel> _removingQuestions = [];
    private CancellationTokenSource? _removalCts;

    public QuestionRemovalAnimator(Action requestFocus, Func<object?> getDataContext)
    {
        _requestFocus = requestFocus;
        _getDataContext = getDataContext;
    }

    public bool IsRemoving(QuestionEditorViewModel question) =>
        _removingQuestions.Contains(question);

    public int RemovingCount => _removingQuestions.Count;

    public async Task OnRemoveClickAsync(
        object? sender,
        RoutedEventArgs e,
        QuizEditorViewModel editor,
        ItemsControl questionsList)
    {
        if (sender is not Control { DataContext: QuestionEditorViewModel question }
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

        var container = questionsList.ContainerFromItem(question) as Control;
        var card = container is null ? null : QuestionCardVisuals.Find(container);
        var removed = false;

        try
        {
            if (card is not null && container is not null)
            {
                card.IsHitTestVisible = false;
                questionsList.UpdateLayout();
                var height = Math.Max(container.Bounds.Height, 1);

                await FadeOutAsync(card, cts.Token);
                await CollapseAsync(container, height, cts.Token);
            }

            if (cts.IsCancellationRequested
                || !ReferenceEquals(_getDataContext(), editor)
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
            if (removed || ReferenceEquals(_getDataContext(), editor))
            {
                _requestFocus();
            }
        }
    }

    public void CancelInFlight()
    {
        if (_removalCts is { } cts)
        {
            _ = cts.CancelAsync();
        }

        _removingQuestions.Clear();
    }

    private static async Task FadeOutAsync(Control card, CancellationToken cancellationToken)
    {
        var stepDelay = s_fadeOutDuration / FadeSteps;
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
        var stepDelay = s_collapseDuration / CollapseSteps;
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
            card.ClearValue(Visual.OpacityProperty);
            card.ClearValue(InputElement.IsHitTestVisibleProperty);
        }

        if (container is not null)
        {
            container.ClearValue(Layoutable.MaxHeightProperty);
            container.ClearValue(Visual.ClipToBoundsProperty);
        }
    }

    private sealed class DurationRestore(TimeSpan fadeOut, TimeSpan collapse) : IDisposable
    {
        public void Dispose() => SetDurations(fadeOut, collapse);
    }
}
