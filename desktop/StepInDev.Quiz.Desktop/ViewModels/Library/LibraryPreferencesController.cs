using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class LibraryPreferencesController
{
    private readonly MainViewModel _shell;
    private readonly Action<Exception> _notifyError;
    private readonly Func<UiPreferences, LibrarySortOrder, UiPreferences> _withSortOrder;
    private readonly Func<UiPreferences, IReadOnlyList<Guid>, UiPreferences> _withCollapsedFolderIds;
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
}
