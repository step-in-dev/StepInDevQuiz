using Avalonia.Controls;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class AttemptAnswersWindowController
{
    private readonly Func<bool> _isDisposed;
    private readonly Func<CancellationToken> _lifetime;
    private readonly Func<Guid, CancellationToken, Task<QuizAttemptDetail>> _loadDetail;
    private readonly object _gate = new();
    private int _loadGeneration;
    private Guid? _loadingAttemptId;
    private CancellationTokenSource? _loadCts;
    private CancellationTokenSource? _snapshotCts;
    private QuizAttemptAnswersViewModel? _openAnswers;
    private QuizAttemptAnswersWindow? _window;
    private Func<string, CancellationToken, Task<QuizImageData?>>? _loadImage;
    private AttemptImagePreviewStore _imageStore = new(null);

    public AttemptAnswersWindowController(
        Func<bool> isDisposed,
        Func<CancellationToken> lifetime,
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>> loadDetail)
    {
        _isDisposed = isDisposed;
        _lifetime = lifetime;
        _loadDetail = loadDetail;
        ShowAnswers = ShowAnswersCore;
        ActivateAnswers = ActivateAnswersCore;
        CloseAnswers = CloseAnswersCore;
    }

    internal QuizAttemptAnswersViewModel? OpenAnswersViewModel => _openAnswers;

    internal Func<AttemptAnswerActions?>? ActionsFactory { get; set; }

    internal Func<string, CancellationToken, Task<QuizImageData?>>? LoadImage
    {
        get
        {
            lock (_gate)
            {
                return _loadImage;
            }
        }
        set
        {
            lock (_gate)
            {
                _loadImage = value;
                _imageStore = new AttemptImagePreviewStore(value);
            }
        }
    }

    internal Action<QuizAttemptAnswersViewModel> ShowAnswers { get; set; }

    internal Action ActivateAnswers { get; set; }

    internal Action CloseAnswers { get; set; }

    public async Task OpenAsync(QuizAttemptRowViewModel? row)
    {
        if (row is null || !row.CanViewAnswers || _isDisposed())
        {
            return;
        }

        int generation;
        QuizAttemptAnswersViewModel viewModel;
        QuizAttemptAnswersViewModel? previous;
        lock (_gate)
        {
            if (_isDisposed())
            {
                return;
            }

            if (IsAttemptAlreadyOpenUnlocked(row.Id))
            {
                if (_loadingAttemptId is Guid loading && loading != row.Id)
                {
                    CancelLoad();
                }

                ActivateAnswers();
                return;
            }

            if (_loadingAttemptId == row.Id)
            {
                ActivateAnswers();
                return;
            }

            generation = CancelLoad();
            ReleaseSnapshot();
            var loadCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime());
            _loadCts = loadCts;
            _loadingAttemptId = row.Id;
            viewModel = new QuizAttemptAnswersViewModel(
                row.ToSummary(),
                _loadDetail,
                ActionsFactory?.Invoke(),
                _imageStore,
                loadCts.Token);
            viewModel.IsLoading = true;
            previous = _openAnswers;
            _openAnswers = viewModel;
            ShowAnswers(viewModel);
        }

        previous?.Dispose();

        try
        {
            await viewModel.LoadSnapshotAsync();
        }
        catch (OperationCanceledException)
        {
            return;
        }

        lock (_gate)
        {
            if (_isDisposed() || generation != _loadGeneration)
            {
                return;
            }

            ReleaseSnapshot();
            _snapshotCts = _loadCts;
            _loadCts = null;
            _loadingAttemptId = null;
        }
    }

    public void NotifyListRevision(IReadOnlyList<QuizAttemptSummary> summaries)
    {
        QuizAttemptAnswersViewModel? open;
        lock (_gate)
        {
            open = _openAnswers;
        }

        if (open is null)
        {
            return;
        }

        var matching = summaries.FirstOrDefault(item => item.Id == open.AttemptId);
        open.NotifyListRevision(matching);
    }

    public void CloseOpen()
    {
        bool close;
        QuizAttemptAnswersViewModel? previous;
        lock (_gate)
        {
            CancelLoad();
            ReleaseSnapshot();
            close = _openAnswers is not null || _window is not null;
            previous = _openAnswers;
            _openAnswers = null;
        }

        if (close)
        {
            CloseAnswers();
        }

        previous?.Dispose();
    }

    internal void NotifyWindowClosed()
    {
        QuizAttemptAnswersViewModel? previous;
        lock (_gate)
        {
            CancelLoad();
            ReleaseSnapshot();
            _window = null;
            previous = _openAnswers;
            _openAnswers = null;
        }

        previous?.Dispose();
    }

    public void ClearImageCache()
    {
        AttemptImagePreviewStore store;
        lock (_gate)
        {
            store = _imageStore;
        }

        store.Clear();
    }

    private int CancelLoad()
    {
        var generation = Interlocked.Increment(ref _loadGeneration);
        _loadingAttemptId = null;
        if (_loadCts is not null)
        {
            _loadCts.Cancel();
            _loadCts.Dispose();
            _loadCts = null;
        }

        return generation;
    }

    private void ReleaseSnapshot()
    {
        if (_snapshotCts is null)
        {
            return;
        }

        _snapshotCts.Cancel();
        _snapshotCts.Dispose();
        _snapshotCts = null;
    }

    private void ShowAnswersCore(QuizAttemptAnswersViewModel viewModel)
    {
        if (_window is null)
        {
            var window = new QuizAttemptAnswersWindow
            {
                DataContext = viewModel
            };
            window.Closed += OnWindowClosed;
            _window = window;
            var owner = ShellDialogs.GetOwnerWindow();
            if (owner is not null)
            {
                window.Show(owner);
            }
            else
            {
                window.Show();
            }

            return;
        }

        _window.DataContext = viewModel;
        _window.Activate();
    }

    private void ActivateAnswersCore() => _window?.Activate();

    private void CloseAnswersCore()
    {
        var window = _window;
        if (window is null)
        {
            return;
        }

        _window = null;
        window.Closed -= OnWindowClosed;
        window.Close();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            window.Closed -= OnWindowClosed;
        }

        NotifyWindowClosed();
    }

    private bool IsAttemptAlreadyOpenUnlocked(Guid attemptId)
    {
        if (_openAnswers is not { } open || open.AttemptId != attemptId || open.HasError)
        {
            return false;
        }

        return open.Items.Count > 0 || _loadingAttemptId == attemptId;
    }
}
