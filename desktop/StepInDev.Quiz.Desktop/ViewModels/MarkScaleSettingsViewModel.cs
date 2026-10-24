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
        var maxUsed = Bands
            .Select(band => ToPercent(band.MaxPercent, -1))
            .DefaultIfEmpty(-1)
            .Max();

        if (maxUsed < MarkScalePreferences.MaxPercent)
        {
            var min = maxUsed + 1;
            Bands.Add(new MarkScaleBandEditorViewModel(min, MarkScalePreferences.MaxPercent));
            return;
        }

        // Scale already reaches 100% — add a blank row the user must adjust (or remove).
        Bands.Add(new MarkScaleBandEditorViewModel(0, 0));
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
            if (Bands.Any(band => string.IsNullOrWhiteSpace(band.Label)))
            {
                Status = "Укажите оценку для каждого диапазона или удалите пустые строки.";
                return;
            }

            var preferences = BuildPreferences().NormalizedAndValidated();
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
                ToPercent(band.MinPercent, MarkScalePreferences.MinPercent),
                ToPercent(band.MaxPercent, MarkScalePreferences.MaxPercent),
                band.Label ?? string.Empty))
            .ToArray();
        return new MarkScalePreferences(Enabled, bands);
    }

    private static int ToPercent(decimal? value, int fallback)
    {
        if (value is null)
        {
            return fallback;
        }

        var rounded = (int)Math.Round(value.Value, MidpointRounding.AwayFromZero);
        return Math.Clamp(rounded, MarkScalePreferences.MinPercent, MarkScalePreferences.MaxPercent);
    }
}
