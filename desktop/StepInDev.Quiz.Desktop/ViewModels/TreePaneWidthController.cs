using System.Diagnostics;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class TreePaneWidthController
{
    private readonly MainViewModel _shell;
    private readonly DebounceGate _saveGate = new();
    private bool _suppressSave;
    private bool _hasLoadedOrEdited;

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

        var preferences = (await _shell.Services.For<IUiPreferencesStore>().UseAsync(store => store.Load()))
            .Normalized();
        ApplyLoadedIfUnset(preferences);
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

        _ = PersistAsync(normalized);
    }

    private async Task PersistAsync(double width)
    {
        try
        {
            await _saveGate.RunAsync(async cancellationToken =>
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
            _shell.NotifyCaughtError(ex);
        }
    }
}
