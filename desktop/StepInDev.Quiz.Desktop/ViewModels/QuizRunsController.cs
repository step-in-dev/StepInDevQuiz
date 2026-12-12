using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Teacher-side run («группа») selection state for the results panel.
/// Pure state machine: the panel owns polling/IO and passes each fresh overview in.
/// </summary>
public sealed partial class QuizRunsController : ViewModelBase
{
    public const int MaxVisibleChips = 4;

    private Guid? _quizId;
    private IReadOnlyList<QuizRunSummary> _summaries = [];
    private ICommand? _selectCommand;
    private string _stripSignature = string.Empty;

    public ObservableCollection<QuizRunChipViewModel> VisibleChips { get; } = [];

    public ObservableCollection<QuizRunMenuItemViewModel> OverflowItems { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AllChipText))]
    public partial QuizRunChipViewModel? AllRunsChip { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveRunId))]
    [NotifyPropertyChangedFor(nameof(HasSelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedLabel))]
    [NotifyPropertyChangedFor(nameof(SelectedBadgeText))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    [NotifyPropertyChangedFor(nameof(IsViewingArchivedRun))]
    [NotifyPropertyChangedFor(nameof(ArchivedBannerText))]
    public partial Guid? SelectedRunId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveRunId))]
    [NotifyPropertyChangedFor(nameof(HasSelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedLabel))]
    [NotifyPropertyChangedFor(nameof(SelectedBadgeText))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    [NotifyPropertyChangedFor(nameof(IsViewingArchivedRun))]
    [NotifyPropertyChangedFor(nameof(ArchivedBannerText))]
    public partial bool IsAllRunsSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRuns))]
    [NotifyPropertyChangedFor(nameof(ShowAllOption))]
    [NotifyPropertyChangedFor(nameof(TotalAttemptCount))]
    [NotifyPropertyChangedFor(nameof(SelectedLabel))]
    [NotifyPropertyChangedFor(nameof(SelectedBadgeText))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    [NotifyPropertyChangedFor(nameof(ActiveRun))]
    [NotifyPropertyChangedFor(nameof(IsViewingArchivedRun))]
    [NotifyPropertyChangedFor(nameof(ArchivedBannerText))]
    [NotifyPropertyChangedFor(nameof(HasOverflowRuns))]
    [NotifyPropertyChangedFor(nameof(OverflowButtonText))]
    [NotifyPropertyChangedFor(nameof(AllChipText))]
    public partial int RunCount { get; set; }

    public IReadOnlyList<QuizRunSummary> Summaries => _summaries;

    public bool HasRuns => RunCount > 0;

    public bool ShowAllOption => RunCount >= 2;

    public bool HasOverflowRuns => OverflowItems.Count > 0;

    public string OverflowButtonText => $"Ещё ({OverflowItems.Count})";

    public string AllChipText => AllRunsChip?.ChipText ?? string.Empty;

    public Guid? EffectiveRunId => IsAllRunsSelected ? null : SelectedRunId;

    public bool HasSelectedRun => !IsAllRunsSelected && SelectedRun is not null;

    public QuizRunSummary? SelectedRun =>
        SelectedRunId is Guid id ? _summaries.FirstOrDefault(run => run.Id == id) : null;

    public QuizRunSummary? ActiveRun => _summaries.FirstOrDefault(run => run.IsActive);

    public bool IsViewingArchivedRun =>
        HasSelectedRun && SelectedRun is { IsActive: false } && ActiveRun is not null;

    public string ArchivedBannerText =>
        ActiveRun is { } active
            ? $"Просмотр прошлой группы · Новые попытки идут в «{FormatLabel(active)}»"
            : string.Empty;

    public int TotalAttemptCount => _summaries.Sum(run => run.AttemptCount);

    public string SelectedLabel
    {
        get
        {
            if (IsAllRunsSelected)
            {
                return "Все группы";
            }

            return SelectedRun is { } run ? FormatLabel(run) : "Группа";
        }
    }

    public string SelectedBadgeText
    {
        get
        {
            if (_summaries.Count == 0)
            {
                return SelectedLabel;
            }

            var count = !IsAllRunsSelected && SelectedRun is { } selected
                ? selected.AttemptCount
                : TotalAttemptCount;
            return $"{SelectedLabel} ({count})";
        }
    }

    public bool ShowClearAllAttempts => RunCount <= 1 || IsAllRunsSelected;

    public string ClearAttemptsHeader =>
        IsAllRunsSelected && ShowAllOption ? "Очистить все результаты…" : "Очистить результаты…";

    public void AttachCommands(ICommand selectRunIdCommand)
    {
        _selectCommand = selectRunIdCommand;
        _stripSignature = string.Empty;
        RebuildStripItems();
    }

    public void ApplyOverview(Guid quizId, QuizRunsOverview overview)
    {
        ArgumentNullException.ThrowIfNull(overview);
        var quizChanged = _quizId != quizId;
        _quizId = quizId;
        _summaries = overview.Runs;

        if (quizChanged)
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
        OnPropertyChanged(nameof(SelectedLabel));
        OnPropertyChanged(nameof(SelectedBadgeText));
        OnPropertyChanged(nameof(TotalAttemptCount));
        OnPropertyChanged(nameof(ShowClearAllAttempts));
        OnPropertyChanged(nameof(ClearAttemptsHeader));
        NotifyStripDerived();
        RebuildStripItems();
    }

    /// <summary>Drops all runs/selection (quiz switched, deselected, or tracking off).</summary>
    public void Reset()
    {
        _quizId = null;
        _summaries = [];
        SelectedRunId = null;
        IsAllRunsSelected = false;
        RunCount = 0;
        AllRunsChip = null;
        OnPropertyChanged(nameof(Summaries));
        NotifyStripDerived();
        RebuildStripItems();
    }

    public void Select(Guid? runId)
    {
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

        RebuildStripItems();
    }

    public QuizRunSummary? GetRun(Guid? runId) =>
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

    public static string FormatLabel(QuizRunSummary run)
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

    private void RebuildStripItems()
    {
        var signature = BuildSignature();
        if (signature == _stripSignature)
        {
            return;
        }

        _stripSignature = signature;
        var (visibleRuns, overflowRuns) = BuildVisibleRuns();
        VisibleChips.Clear();
        foreach (var run in visibleRuns)
        {
            VisibleChips.Add(QuizRunChipViewModel.ForRun(
                run,
                _selectCommand,
                isSelected: !IsAllRunsSelected && SelectedRunId == run.Id));
        }

        OverflowItems.Clear();
        foreach (var run in overflowRuns)
        {
            OverflowItems.Add(QuizRunMenuItemViewModel.Run(
                run,
                _selectCommand,
                isChecked: !IsAllRunsSelected && SelectedRunId == run.Id));
        }

        AllRunsChip = ShowAllOption
            ? QuizRunChipViewModel.AllRuns(TotalAttemptCount, _selectCommand, IsAllRunsSelected)
            : null;
        NotifyStripDerived();
    }

    private (List<QuizRunSummary> Visible, List<QuizRunSummary> Overflow) BuildVisibleRuns()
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
            $"{run.Id:N}|{run.Name}|{run.AttemptCount}|{run.IsActive}"));
        var commands = _selectCommand is null ? "0" : "1";
        return $"{_quizId:N}|{runs}|sel={SelectedRunId:N}|all={IsAllRunsSelected}|cmd={commands}";
    }
}
