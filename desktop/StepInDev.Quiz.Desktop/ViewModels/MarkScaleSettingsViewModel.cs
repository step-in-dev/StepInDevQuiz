using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MarkScaleSettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private bool _suppressFromCascade;
    private List<int> _committedFroms = [];

    public MarkScaleSettingsViewModel(MainViewModel shell)
    {
        _shell = shell;
        Bands.CollectionChanged += OnBandsCollectionChanged;
    }

    public Action? CloseRequested { get; set; }

    public ObservableCollection<MarkScaleBandEditorViewModel> Bands { get; } = [];

    [ObservableProperty]
    public partial bool Enabled { get; set; } = MarkScalePreferences.DefaultEnabled;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    partial void OnEnabledChanged(bool value)
    {
        if (_suppressFromCascade || !value || Bands.Count >= MarkScalePreferences.MinBandCount)
        {
            return;
        }

        // Turning marks on with 0–1 rows (e.g. after loading a disabled-empty scale) is not a usable
        // scale; seed the factory bands the same way load does for invalid enabled scales.
        ApplyPreferences(MarkScalePreferences.Empty with { Enabled = true });
    }

    public async Task LoadAsync()
    {
        try
        {
            var preferences = await _shell.UseMarkScalePreferencesStoreAsync(store => store.Load());
            ApplyPreferences(preferences.Normalized());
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
        if (Bands.Count >= MarkScalePreferences.MaxBandCount)
        {
            return;
        }

        var froms = CurrentFroms();
        var nextFrom = froms.Count == 0
            ? MarkScalePreferences.MinPercent
            : Math.Min(MarkScalePreferences.MaxPercent, froms[^1] + 1);
        froms.Add(nextFrom);
        MarkScalePreferences.RepairThresholds(froms);

        _suppressFromCascade = true;
        try
        {
            Bands.Add(new MarkScaleBandEditorViewModel());
            WriteFromsToBands(froms);
            RefreshToPercents();
        }
        finally
        {
            _suppressFromCascade = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemoveBand))]
    private void RemoveBand(MarkScaleBandEditorViewModel? band)
    {
        if (band is null || !CanRemoveBand(band))
        {
            return;
        }

        _suppressFromCascade = true;
        try
        {
            Bands.Remove(band);
            if (Bands.Count == 0)
            {
                _committedFroms = [];
                return;
            }

            var froms = CurrentFroms();
            MarkScalePreferences.RepairThresholds(froms);
            WriteFromsToBands(froms);
            RefreshToPercents();
        }
        finally
        {
            _suppressFromCascade = false;
        }
    }

    private bool CanRemoveBand(MarkScaleBandEditorViewModel? _) =>
        Bands.Count > MarkScalePreferences.MinBandCount;

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            if (Bands.Any(band => string.IsNullOrWhiteSpace(band.Label)))
            {
                Status = "Укажите отметку для каждого диапазона или удалите пустые строки.";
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

    private void ApplyPreferences(MarkScalePreferences preferences)
    {
        _suppressFromCascade = true;
        try
        {
            Enabled = preferences.Enabled;
            ClearBands();
            foreach (var band in preferences.Bands)
            {
                Bands.Add(new MarkScaleBandEditorViewModel(
                    band.FromPercentInclusive,
                    toPercent: MarkScalePreferences.MaxPercent,
                    band.Label));
            }

            WriteFromsToBands(preferences.Bands.Select(b => b.FromPercentInclusive).ToList());
            RefreshToPercents();
        }
        finally
        {
            _suppressFromCascade = false;
        }
    }

    private MarkScalePreferences BuildPreferences()
    {
        var froms = CurrentFroms();
        var bands = Bands
            .Select((band, index) => new MarkScaleBand(
                index < froms.Count ? froms[index] : MarkScalePreferences.MinPercent,
                band.Label ?? string.Empty))
            .ToArray();
        return new MarkScalePreferences(Enabled, bands);
    }

    private void OnBandsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (MarkScaleBandEditorViewModel band in e.OldItems)
            {
                band.PropertyChanged -= OnBandPropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (MarkScaleBandEditorViewModel band in e.NewItems)
            {
                band.PropertyChanged += OnBandPropertyChanged;
            }
        }

        RemoveBandCommand.NotifyCanExecuteChanged();

        if (!_suppressFromCascade)
        {
            RefreshToPercents();
        }
    }

    private void OnBandPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressFromCascade || sender is not MarkScaleBandEditorViewModel band)
        {
            return;
        }

        if (e.PropertyName != nameof(MarkScaleBandEditorViewModel.FromPercent))
        {
            return;
        }

        var index = Bands.IndexOf(band);
        if (index < 0)
        {
            return;
        }

        // Cleared NumericUpDown: leave thresholds unchanged mid-edit; Assist restores on LostFocus.
        // CurrentFroms() already falls back to _committedFroms while FromPercent is null.
        if (band.FromPercent is null)
        {
            return;
        }

        var froms = CurrentFroms();
        MarkScalePreferences.ApplyFromEdit(froms, index, ToPercent(band.FromPercent.Value));
        _suppressFromCascade = true;
        try
        {
            WriteFromsToBands(froms);
            RefreshToPercents();
        }
        finally
        {
            _suppressFromCascade = false;
        }
    }

    private List<int> CurrentFroms()
    {
        var froms = new List<int>(Bands.Count);
        for (var i = 0; i < Bands.Count; i++)
        {
            if (Bands[i].FromPercent is { } value)
            {
                froms.Add(ToPercent(value));
                continue;
            }

            if (i < _committedFroms.Count)
            {
                froms.Add(_committedFroms[i]);
                continue;
            }

            froms.Add(i == 0 ? MarkScalePreferences.MinPercent : i);
        }

        return froms;
    }

    private void WriteFromsToBands(List<int> froms)
    {
        _committedFroms = [.. froms];
        for (var i = 0; i < Bands.Count && i < froms.Count; i++)
        {
            Bands[i].FromPercent = froms[i];
            Bands[i].IsFromEditable = i > 0;
        }
    }

    private void RefreshToPercents()
    {
        var froms = CurrentFroms();
        var bandCount = Bands.Count;
        for (var i = 0; i < bandCount; i++)
        {
            var (minFrom, maxFrom) = MarkScalePreferences.FeasibleFromRange(i, bandCount);
            Bands[i].IsFromEditable = i > 0;
            Bands[i].MinFromPercent = minFrom;
            Bands[i].MaxFromPercent = maxFrom;
            Bands[i].ToPercent = froms.Count == 0
                ? MarkScalePreferences.MaxPercent
                : MarkScalePreferences.ToPercentInclusive(froms, Math.Min(i, froms.Count - 1));
        }
    }

    private void ClearBands()
    {
        foreach (var band in Bands)
        {
            band.PropertyChanged -= OnBandPropertyChanged;
        }

        Bands.Clear();
        _committedFroms = [];
    }

    private static int ToPercent(decimal value)
    {
        var rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
        return Math.Clamp(rounded, MarkScalePreferences.MinPercent, MarkScalePreferences.MaxPercent);
    }
}
