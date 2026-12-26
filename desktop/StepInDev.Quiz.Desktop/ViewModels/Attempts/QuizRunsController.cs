using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Attempts;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Teacher-side run («группа») selection state for the results panel.
/// Pure state machine: the panel owns polling/IO and passes each fresh overview in.
/// </summary>
public sealed partial class QuizRunsController : ViewModelBase
{
    public const int MaxVisibleChips = 4;

    private Guid? _ownerId;
    private IReadOnlyList<IAttemptRunSummary> _summaries = [];
    private string _stripSignature = string.Empty;

    public ObservableCollection<QuizRunChipViewModel> VisibleChips { get; } = [];

    public ObservableCollection<QuizRunOptionViewModel> OverflowItems { get; } = [];

    /// <summary>Raised once per actual (SelectedRunId, IsAllRunsSelected) transition.</summary>
    public event EventHandler? SelectionChanged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveRunId))]
    [NotifyPropertyChangedFor(nameof(HasSelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedRun))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    [NotifyPropertyChangedFor(nameof(IsViewingArchivedRun))]
    [NotifyPropertyChangedFor(nameof(ArchivedBannerText))]
    public partial Guid? SelectedRunId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveRunId))]
    [NotifyPropertyChangedFor(nameof(HasSelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedRun))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    [NotifyPropertyChangedFor(nameof(IsViewingArchivedRun))]
    [NotifyPropertyChangedFor(nameof(ArchivedBannerText))]
    public partial bool IsAllRunsSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRuns))]
    [NotifyPropertyChangedFor(nameof(ShowAllOption))]
    [NotifyPropertyChangedFor(nameof(TotalAttemptCount))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    [NotifyPropertyChangedFor(nameof(ActiveRun))]
    [NotifyPropertyChangedFor(nameof(IsViewingArchivedRun))]
    [NotifyPropertyChangedFor(nameof(ArchivedBannerText))]
    [NotifyPropertyChangedFor(nameof(HasOverflowRuns))]
    [NotifyPropertyChangedFor(nameof(OverflowButtonText))]
    [NotifyPropertyChangedFor(nameof(AllChipText))]
    public partial int RunCount { get; set; }

    public IReadOnlyList<IAttemptRunSummary> Summaries => _summaries;

    public bool HasRuns => RunCount > 0;

    public bool ShowAllOption => RunCount >= 2;

    public bool HasOverflowRuns => OverflowItems.Count > 0;

    public string OverflowButtonText => $"Ещё ({OverflowItems.Count})";

    public string AllChipText => $"Все ({TotalAttemptCount})";

    public Guid? EffectiveRunId => IsAllRunsSelected ? null : SelectedRunId;

    public bool HasSelectedRun => !IsAllRunsSelected && SelectedRun is not null;

    public IAttemptRunSummary? SelectedRun =>
        SelectedRunId is Guid id ? _summaries.FirstOrDefault(run => run.Id == id) : null;

    public IAttemptRunSummary? ActiveRun => _summaries.FirstOrDefault(run => run.IsActive);

    public bool IsViewingArchivedRun =>
        HasSelectedRun && SelectedRun is { IsActive: false } && ActiveRun is not null;

    public string ArchivedBannerText =>
        ActiveRun is { } active
            ? $"Просмотр прошлой группы · Новые попытки идут в «{FormatLabel(active)}»"
            : string.Empty;

    public int TotalAttemptCount => _summaries.Sum(run => run.AttemptCount);

    public bool ShowClearAllAttempts => RunCount <= 1 || IsAllRunsSelected;

    public string ClearAttemptsHeader =>
        IsAllRunsSelected && ShowAllOption ? "Очистить все результаты…" : "Очистить результаты…";

    public void ApplyOverview(Guid quizId, QuizRunsOverview overview)
    {
        ArgumentNullException.ThrowIfNull(overview);
        ApplyOverview(quizId, overview.Runs);
    }

    public void ApplyOverview(Guid ownerId, IReadOnlyList<IAttemptRunSummary> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        var previousSelection = (SelectedRunId, IsAllRunsSelected);
        var ownerChanged = _ownerId != ownerId;
        _ownerId = ownerId;
        _summaries = runs;

        if (ownerChanged)
        {
            ResetSelectionToActive();
        }
        else
        {
            NormalizeSelection();
        }

        RunCount = _summaries.Count;
        OnPropertyChanged(nameof(Summaries));
        OnPropertyChanged(nameof(SelectedRun));
        OnPropertyChanged(nameof(TotalAttemptCount));
        OnPropertyChanged(nameof(ShowClearAllAttempts));
        OnPropertyChanged(nameof(ClearAttemptsHeader));
        if (RebuildStripItems())
        {
            NotifyStripDerived();
        }

        RaiseSelectionChangedIfChanged(previousSelection);
    }

    /// <summary>Drops all runs/selection (owner switched, deselected, or tracking off).</summary>
    public void Reset()
    {
        var previousSelection = (SelectedRunId, IsAllRunsSelected);
        _ownerId = null;
        _summaries = [];
        SelectedRunId = null;
        IsAllRunsSelected = false;
        RunCount = 0;
        OnPropertyChanged(nameof(Summaries));
        if (RebuildStripItems())
        {
            NotifyStripDerived();
        }

        RaiseSelectionChangedIfChanged(previousSelection);
    }

    public void Select(Guid? runId)
    {
        var previousSelection = (SelectedRunId, IsAllRunsSelected);
        if (runId is null)
        {
            SelectedRunId = null;
            IsAllRunsSelected = true;
        }
        else
        {
            SelectedRunId = runId;
            IsAllRunsSelected = false;
        }

        if (RebuildStripItems())
        {
            NotifyStripDerived();
        }

        RaiseSelectionChangedIfChanged(previousSelection);
    }

    public IAttemptRunSummary? GetRun(Guid? runId) =>
        runId is Guid id ? _summaries.FirstOrDefault(run => run.Id == id) : null;

    public string LabelFor(Guid? runId) =>
        GetRun(runId) is { } run ? FormatLabel(run) : "Группа";

    public int GetRunDisplayOrder(Guid runId)
    {
        for (var i = 0; i < _summaries.Count; i++)
        {
            if (_summaries[i].Id == runId)
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    public bool IsRunActive(Guid runId) => GetRun(runId)?.IsActive ?? false;

    public static string FormatLabel(IAttemptRunSummary run)
    {
        if (!string.IsNullOrWhiteSpace(run.Name))
        {
            return run.Name.Trim();
        }

        var local = run.CreatedAt.ToLocalTime();
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        var format = local.Year == DateTimeOffset.Now.Year
            ? "d MMM, HH:mm"
            : "d MMM yyyy, HH:mm";
        return local.ToString(format, culture);
    }

    private void RaiseSelectionChangedIfChanged((Guid? RunId, bool IsAllRuns) previousSelection)
    {
        if (previousSelection.RunId != SelectedRunId
            || previousSelection.IsAllRuns != IsAllRunsSelected)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ResetSelectionToActive()
    {
        var active = _summaries.FirstOrDefault(run => run.IsActive);
        SelectedRunId = active?.Id;
        IsAllRunsSelected = false;
    }

    private void NormalizeSelection()
    {
        if (_summaries.Count == 0)
        {
            SelectedRunId = null;
            IsAllRunsSelected = false;
            return;
        }

        if (_summaries.Count == 1)
        {
            SelectedRunId = _summaries[0].Id;
            IsAllRunsSelected = false;
            return;
        }

        if (IsAllRunsSelected)
        {
            return;
        }

        if (SelectedRunId is Guid id && _summaries.Any(run => run.Id == id))
        {
            return;
        }

        var active = _summaries.FirstOrDefault(run => run.IsActive);
        SelectedRunId = active?.Id;
        if (SelectedRunId is null)
        {
            IsAllRunsSelected = true;
        }
    }

    private bool RebuildStripItems()
    {
        var signature = BuildSignature();
        if (signature == _stripSignature)
        {
            return false;
        }

        _stripSignature = signature;
        var (visibleRuns, overflowRuns) = BuildVisibleRuns();
        VisibleChips.Clear();
        foreach (var run in visibleRuns)
        {
            VisibleChips.Add(QuizRunChipViewModel.ForRun(
                run,
                isSelected: !IsAllRunsSelected && SelectedRunId == run.Id));
        }

        OverflowItems.Clear();
        foreach (var run in overflowRuns)
        {
            OverflowItems.Add(QuizRunOptionViewModel.FromRun(run));
        }

        return true;
    }

    private (List<IAttemptRunSummary> Visible, List<IAttemptRunSummary> Overflow) BuildVisibleRuns()
    {
        if (_summaries.Count <= MaxVisibleChips)
        {
            return ([.. _summaries], []);
        }

        var visible = _summaries.Take(MaxVisibleChips).ToList();
        if (!IsAllRunsSelected && SelectedRunId is Guid id
            && visible.All(run => run.Id != id)
            && GetRun(id) is { } selected)
        {
            visible[^1] = selected;
        }

        var visibleIds = visible.Select(run => run.Id).ToHashSet();
        var overflow = _summaries.Where(run => !visibleIds.Contains(run.Id)).ToList();
        return (visible, overflow);
    }

    private void NotifyStripDerived()
    {
        OnPropertyChanged(nameof(ActiveRun));
        OnPropertyChanged(nameof(IsViewingArchivedRun));
        OnPropertyChanged(nameof(ArchivedBannerText));
        OnPropertyChanged(nameof(HasOverflowRuns));
        OnPropertyChanged(nameof(OverflowButtonText));
        OnPropertyChanged(nameof(AllChipText));
    }

    private string BuildSignature()
    {
        var runs = string.Join(";", _summaries.Select(run =>
            $"{run.Id:N}|{run.Name}|{run.CreatedAt.UtcTicks}|{run.AttemptCount}|{run.IsActive}"));
        return $"{_ownerId:N}|{runs}|sel={SelectedRunId:N}|all={IsAllRunsSelected}";
    }
}
