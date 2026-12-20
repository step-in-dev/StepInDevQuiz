using System.Diagnostics;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class TreePaneWidthController
{
    private readonly MainViewModel _shell;
    private readonly DebounceGate _saveGate = new();
    private bool _suppressSave;
    private bool _hasLoadedOrEdited;
    private int _editGeneration;
    private int _savedGeneration;

    public TreePaneWidthController(MainViewModel shell)
    {
        _shell = shell;
    }

    public async Task EnsureLoadedAsync()
    {
        if (_hasLoadedOrEdited || !_shell.Services.IsReady)
        {
            return;
        }

        try
        {
            var preferences = (await _shell.Services.For<IUiPreferencesStore>().UseAsync(store => store.Load()))
                .Normalized();
            ApplyLoadedIfUnset(preferences);
        }
        catch (Exception ex)
        {
            _shell.NotifyCaughtError(ex);
        }
    }

    public void ApplyLoadedIfUnset(UiPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        if (_hasLoadedOrEdited)
        {
            return;
        }

        _hasLoadedOrEdited = true;
        var width = preferences.Normalized().TreePaneWidth;
        _suppressSave = true;
        try
        {
            _shell.TreePaneWidth = width;
        }
        finally
        {
            _suppressSave = false;
        }
    }

    public void HandleChanged(double value, Action<double> applyNormalized)
    {
        if (_suppressSave)
        {
            return;
        }

        _hasLoadedOrEdited = true;
        var normalized = new UiPreferences(value).Normalized().TreePaneWidth;
        if (double.IsNaN(value) || Math.Abs(normalized - value) > 0.01)
        {
            applyNormalized(normalized);
            return;
        }

        if (!_shell.Services.IsReady)
        {
            return;
        }

        var generation = ++_editGeneration;
        _ = PersistAsync(normalized, generation);
    }

    public async Task FlushAsync()
    {
        if (_editGeneration == _savedGeneration || !_shell.Services.IsReady)
        {
            return;
        }

        var generation = _editGeneration;
        var width = new UiPreferences(_shell.TreePaneWidth).Normalized().TreePaneWidth;
        try
        {
            await _saveGate.RunAsync(cancellationToken => PersistCoreAsync(width, generation, cancellationToken));
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            _shell.NotifyCaughtError(ex);
        }
    }

    private async Task PersistAsync(double width, int generation)
    {
        try
        {
            await _saveGate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await PersistCoreAsync(width, generation, cancellationToken);
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            _shell.NotifyCaughtError(ex);
        }
    }

    private async Task PersistCoreAsync(double width, int generation, CancellationToken cancellationToken)
    {
        await _shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
            store.Update(current => current with { TreePaneWidth = width }, cancellationToken));
        if (generation == _editGeneration)
        {
            _savedGeneration = generation;
        }
    }
}
