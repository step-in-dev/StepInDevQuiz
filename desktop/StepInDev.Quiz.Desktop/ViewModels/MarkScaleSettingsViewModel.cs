using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MarkScaleSettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public MarkScaleSettingsViewModel(MainViewModel shell)
    {
        _shell = shell;
    }

    public Action? CloseRequested { get; set; }

    public ObservableCollection<MarkScaleBandEditorViewModel> Bands { get; } = [];

    [ObservableProperty]
    public partial bool Enabled { get; set; } = MarkScalePreferences.DefaultEnabled;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public async Task LoadAsync()
    {
        try
        {
            var preferences = await _shell.UseMarkScalePreferencesStoreAsync(store => store.Load());
            ApplyDraft(preferences.Normalized());
            Status = string.Empty;
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private void AddBand()
    {
        Bands.Add(new MarkScaleBandEditorViewModel());
    }

    [RelayCommand]
    private void RemoveBand(MarkScaleBandEditorViewModel? band)
    {
        if (band is null)
        {
            return;
        }

        Bands.Remove(band);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            var preferences = BuildPreferences().Normalized();
            preferences.EnsureNoOverlaps();
            await _shell.UseMarkScalePreferencesStoreAsync(store => store.Save(preferences));
            _shell.ApplyMarkScalePreferences(preferences);
            CloseRequested?.Invoke();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke();
    }

    private void ApplyDraft(MarkScalePreferences preferences)
    {
        Enabled = preferences.Enabled;
        Bands.Clear();
        foreach (var band in preferences.Bands)
        {
            Bands.Add(new MarkScaleBandEditorViewModel(
                band.MinPercentInclusive,
                band.MaxPercentInclusive,
                band.Label));
        }
    }

    private MarkScalePreferences BuildPreferences()
    {
        var bands = Bands
            .Select(band => new MarkScaleBand(
                (int)(band.MinPercent ?? MarkScalePreferences.MinPercent),
                (int)(band.MaxPercent ?? MarkScalePreferences.MaxPercent),
                band.Label ?? string.Empty))
            .ToArray();
        return new MarkScalePreferences(Enabled, bands);
    }
}
