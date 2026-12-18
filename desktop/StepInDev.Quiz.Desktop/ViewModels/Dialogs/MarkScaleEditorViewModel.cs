using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class MarkScaleEditorViewModel : ViewModelBase
{
    private bool _suppressFromCascade;
    private List<int> _committedFroms = [];

    public MarkScaleEditorViewModel(MarkScaleContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Id = content.Id;
        ExistsInStore = true;
        Name = content.Name;
        IsDefaultForNewQuizzes = content.IsDefaultForNewQuizzes;
        Bands.CollectionChanged += OnBandsCollectionChanged;
        ApplyBands(content.Bands);
    }

    public MarkScaleEditorViewModel(Guid id, string name, IReadOnlyList<MarkScaleBand> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        Id = id;
        ExistsInStore = false;
        Name = name;
        Bands.CollectionChanged += OnBandsCollectionChanged;
        ApplyBands(bands);
    }

    public Guid Id { get; }

    /// <summary>True when this scale was loaded from the database (not newly added in this dialog).</summary>
    public bool ExistsInStore { get; }

    public ObservableCollection<MarkScaleBandEditorViewModel> Bands { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial bool IsDefaultForNewQuizzes { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public string DisplayName =>
        string.IsNullOrWhiteSpace(Name) ? "Без названия" : Name.Trim();

    public MarkScaleContent ToContent()
    {
        var froms = CurrentFroms();
        var bands = Bands
            .Select((band, index) => new MarkScaleBand(
                index < froms.Count ? froms[index] : MarkScale.MinPercent,
                band.Label ?? string.Empty))
            .ToArray();
        return new MarkScaleContent(Id, Name ?? string.Empty, bands, IsDefaultForNewQuizzes);
    }

    public bool TryValidate(out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(Name))
        {
            error = "Нужно название шкалы.";
            return false;
        }

        if (Bands.Any(band => string.IsNullOrWhiteSpace(band.Label)))
        {
            error = "Укажите отметку для каждого диапазона или удалите пустые строки.";
            return false;
        }

        try
        {
            var content = ToContent();
            MarkScale.EnsureMinBandCount(MarkScale.NormalizeBands(content.Bands));
            MarkScale.EnsureValidThresholds(MarkScale.NormalizeBands(content.Bands));
            _ = MarkScale.RequireName(content.Name);
            return true;
        }
        catch (InvalidQuizException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    [RelayCommand]
    private void AddBand()
    {
        if (Bands.Count >= MarkScale.MaxBandCount)
        {
            return;
        }

        var froms = CurrentFroms();
        var nextFrom = froms.Count == 0
            ? MarkScale.MinPercent
            : Math.Min(MarkScale.MaxPercent, froms[^1] + 1);
        froms.Add(nextFrom);
        MarkScale.RepairThresholds(froms);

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
            MarkScale.RepairThresholds(froms);
            WriteFromsToBands(froms);
            RefreshToPercents();
        }
        finally
        {
            _suppressFromCascade = false;
        }
    }

    private bool CanRemoveBand(MarkScaleBandEditorViewModel? _) =>
        Bands.Count > MarkScale.MinBandCount;

    private void ApplyBands(IReadOnlyList<MarkScaleBand> bands)
    {
        _suppressFromCascade = true;
        try
        {
            ClearBands();
            foreach (var band in bands)
            {
                Bands.Add(new MarkScaleBandEditorViewModel(
                    band.FromPercentInclusive,
                    toPercent: MarkScale.MaxPercent,
                    band.Label));
            }

            WriteFromsToBands(bands.Select(b => b.FromPercentInclusive).ToList());
            RefreshToPercents();
        }
        finally
        {
            _suppressFromCascade = false;
        }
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

        if (band.FromPercent is null)
        {
            return;
        }

        var froms = CurrentFroms();
        MarkScale.ApplyFromEdit(froms, index, ToPercent(band.FromPercent.Value));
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

            froms.Add(i == 0 ? MarkScale.MinPercent : i);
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
            var (minFrom, maxFrom) = MarkScale.FeasibleFromRange(i, bandCount);
            Bands[i].IsFromEditable = i > 0;
            Bands[i].MinFromPercent = minFrom;
            Bands[i].MaxFromPercent = maxFrom;
            Bands[i].ToPercent = froms.Count == 0
                ? MarkScale.MaxPercent
                : MarkScale.ToPercentInclusive(froms, Math.Min(i, froms.Count - 1));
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
        return Math.Clamp(rounded, MarkScale.MinPercent, MarkScale.MaxPercent);
    }
}
