using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class LayoutWidthsController
{
    private const double WidthTolerance = 0.01;

    private readonly MainViewModel _shell;
    private readonly DeferredWidthState _treePaneWidth;
    private readonly DeferredWidthState _attemptsNameColumnWidth;
    private bool _syncingAttemptsWidth;

    public LayoutWidthsController(MainViewModel shell)
    {
        _shell = shell;
        _treePaneWidth = new DeferredWidthState(
            NormalizeTreePaneWidth,
            width => _shell.TreePaneWidth = width);
        _attemptsNameColumnWidth = new DeferredWidthState(
            NormalizeAttemptsNameColumnWidth,
            ApplyAttemptsNameColumnWidth);
    }

    public void ApplyLoadedIfUnset(UiPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        var normalized = preferences.Normalized();
        _treePaneWidth.ApplyLoadedIfUnset(normalized.TreePaneWidth);
        _attemptsNameColumnWidth.ApplyLoadedIfUnset(normalized.AttemptsNameColumnWidth);
    }

    public void HandleTreePaneWidthChanged(double value, Action<double> applyNormalized) =>
        _treePaneWidth.HandleChanged(value, applyNormalized);

    public void HandleAttemptsNameColumnWidthChanged(double value, Action<double> applyNormalized)
    {
        if (_syncingAttemptsWidth || !_attemptsNameColumnWidth.HandleChanged(value, applyNormalized))
        {
            return;
        }

        _syncingAttemptsWidth = true;
        try
        {
            var normalized = NormalizeAttemptsNameColumnWidth(value);
            if (Math.Abs(_shell.QuizWorkspace.AttemptsPanel.NameColumnWidth - normalized) > WidthTolerance)
            {
                _shell.QuizWorkspace.AttemptsPanel.NameColumnWidth = normalized;
            }

            if (Math.Abs(_shell.TypingWorkspace.AttemptsPanel.NameColumnWidth - normalized) > WidthTolerance)
            {
                _shell.TypingWorkspace.AttemptsPanel.NameColumnWidth = normalized;
            }
        }
        finally
        {
            _syncingAttemptsWidth = false;
        }
    }

    private void ApplyAttemptsNameColumnWidth(double width)
    {
        _shell.QuizWorkspace.AttemptsPanel.NameColumnWidth = width;
        _shell.TypingWorkspace.AttemptsPanel.NameColumnWidth = width;
    }

    public async Task FlushAsync()
    {
        while (_shell.Services.IsReady)
        {
            var treePaneWidth = _treePaneWidth.CapturePendingWidth();
            var attemptsNameColumnWidth = _attemptsNameColumnWidth.CapturePendingWidth();
            if (treePaneWidth is null && attemptsNameColumnWidth is null)
            {
                return;
            }

            if (!await TryPersistAsync(treePaneWidth, attemptsNameColumnWidth))
            {
                return;
            }
        }
    }

    private async Task<bool> TryPersistAsync(double? treePaneWidth, double? attemptsNameColumnWidth)
    {
        try
        {
            await _shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => ApplyPending(current, treePaneWidth, attemptsNameColumnWidth)));
            if (treePaneWidth is { } savedTreeWidth)
            {
                _treePaneWidth.MarkPersisted(savedTreeWidth);
            }

            if (attemptsNameColumnWidth is { } savedAttemptsWidth)
            {
                _attemptsNameColumnWidth.MarkPersisted(savedAttemptsWidth);
            }

            return true;
        }
        catch (Exception ex)
        {
            _shell.NotifyCaughtError(ex);
            return false;
        }
    }

    private static UiPreferences ApplyPending(
        UiPreferences current,
        double? treePaneWidth,
        double? attemptsNameColumnWidth) =>
        current with
        {
            TreePaneWidth = treePaneWidth ?? current.TreePaneWidth,
            AttemptsNameColumnWidth = attemptsNameColumnWidth ?? current.AttemptsNameColumnWidth,
        };

    private static double NormalizeTreePaneWidth(double value) =>
        new UiPreferences(value).Normalized().TreePaneWidth;

    private static double NormalizeAttemptsNameColumnWidth(double value) =>
        new UiPreferences(UiPreferences.DefaultTreePaneWidth, AttemptsNameColumnWidth: value)
            .Normalized()
            .AttemptsNameColumnWidth;

    private sealed class DeferredWidthState
    {
        private readonly Func<double, double> _normalize;
        private readonly Action<double> _apply;
        private bool _suppressChange;
        private bool _hasLoadedOrEdited;
        private double? _persistedWidth;
        private double _pendingWidth;
        private bool _hasPendingEdit;

        public DeferredWidthState(Func<double, double> normalize, Action<double> apply)
        {
            _normalize = normalize;
            _apply = apply;
        }

        public void ApplyLoadedIfUnset(double loadedWidth)
        {
            if (_hasLoadedOrEdited)
            {
                return;
            }

            _hasLoadedOrEdited = true;
            var width = _normalize(loadedWidth);
            _persistedWidth = width;
            _pendingWidth = width;
            _hasPendingEdit = false;
            _suppressChange = true;
            try
            {
                _apply(width);
            }
            finally
            {
                _suppressChange = false;
            }
        }

        public bool HandleChanged(double value, Action<double> applyNormalized)
        {
            if (_suppressChange)
            {
                return false;
            }

            _hasLoadedOrEdited = true;
            var normalized = _normalize(value);
            if (double.IsNaN(value) || Math.Abs(normalized - value) > WidthTolerance)
            {
                applyNormalized(normalized);
                return false;
            }

            _pendingWidth = normalized;
            _hasPendingEdit = _persistedWidth is null || Math.Abs(_persistedWidth.Value - normalized) > WidthTolerance;
            return true;
        }

        public double? CapturePendingWidth() => _hasPendingEdit ? _pendingWidth : null;

        public void MarkPersisted(double persistedWidth)
        {
            _persistedWidth = persistedWidth;
            if (Math.Abs(_pendingWidth - persistedWidth) <= WidthTolerance)
            {
                _hasPendingEdit = false;
            }
        }
    }
}
