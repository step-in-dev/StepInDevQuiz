using System.Diagnostics;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class LibraryPreferencesController
{
    private readonly MainViewModel _shell;
    private readonly Action<Exception> _notifyError;
    private readonly Func<UiPreferences, LibrarySortOrder, UiPreferences> _withSortOrder;
    private readonly Func<UiPreferences, IReadOnlyList<Guid>, UiPreferences> _withCollapsedFolderIds;
    private readonly DebounceGate _treePaneWidthSave = new();
    private bool _suppressTreePaneWidthSave;
    private bool _suppressSortSave;

    public LibraryPreferencesController(
        MainViewModel shell,
        Action<Exception> notifyError,
        Func<UiPreferences, LibrarySortOrder, UiPreferences> withSortOrder,
        Func<UiPreferences, IReadOnlyList<Guid>, UiPreferences> withCollapsedFolderIds)
    {
        _shell = shell;
        _notifyError = notifyError;
        _withSortOrder = withSortOrder;
        _withCollapsedFolderIds = withCollapsedFolderIds;
    }

    public bool IsSortSaveSuppressed => _suppressSortSave;

    public async Task<UiPreferences> LoadAsync() =>
        (await _shell.Services.For<IUiPreferencesStore>().UseAsync(store => store.Load()))
            .Normalized();

    public void RunWithoutTreePaneWidthSave(Action apply)
    {
        _suppressTreePaneWidthSave = true;
        try
        {
            apply();
        }
        finally
        {
            _suppressTreePaneWidthSave = false;
        }
    }

    public void RunWithoutSortSave(Action apply)
    {
        _suppressSortSave = true;
        try
        {
            apply();
        }
        finally
        {
            _suppressSortSave = false;
        }
    }

    public void HandleTreePaneWidthChanged(double value, Action<double> applyNormalized)
    {
        if (_suppressTreePaneWidthSave)
        {
            return;
        }

        var normalized = new UiPreferences(value).Normalized().TreePaneWidth;
        if (Math.Abs(normalized - value) > 0.01)
        {
            applyNormalized(normalized);
            return;
        }

        _ = PersistTreePaneWidthAsync(normalized);
    }

    public async Task PersistSortOrderAsync(LibrarySortOrder order)
    {
        try
        {
            await _shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => _withSortOrder(current, order)));
        }
        catch (Exception ex)
        {
            _notifyError(ex);
        }
    }

    public async Task PersistCollapsedFoldersAsync(Guid[] collapsed, Action rollback)
    {
        try
        {
            await _shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => _withCollapsedFolderIds(current, collapsed)));
        }
        catch (Exception ex)
        {
            rollback();
            _notifyError(ex);
        }
    }

    private async Task PersistTreePaneWidthAsync(double width)
    {
        try
        {
            await _treePaneWidthSave.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await _shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                    store.Update(current => current with { TreePaneWidth = width }, cancellationToken));
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            _notifyError(ex);
        }
    }
}
