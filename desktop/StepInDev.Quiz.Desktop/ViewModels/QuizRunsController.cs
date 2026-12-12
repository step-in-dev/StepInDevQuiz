using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Teacher-side run («проведение») selection state for the results panel.
/// Pure state machine: the panel owns polling/IO and passes each fresh overview in.
/// </summary>
public sealed partial class QuizRunsController : ViewModelBase
{
    private Guid? _quizId;
    private IReadOnlyList<QuizRunSummary> _summaries = [];
    private ICommand? _selectCommand;
    private ICommand? _startNewCommand;
    private string _pickerSignature = string.Empty;

    public ObservableCollection<QuizRunMenuItemViewModel> PickerItems { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveRunId))]
    [NotifyPropertyChangedFor(nameof(HasSelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedLabel))]
    [NotifyPropertyChangedFor(nameof(SelectedBadgeText))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    public partial Guid? SelectedRunId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveRunId))]
    [NotifyPropertyChangedFor(nameof(HasSelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedRun))]
    [NotifyPropertyChangedFor(nameof(SelectedLabel))]
    [NotifyPropertyChangedFor(nameof(SelectedBadgeText))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    public partial bool IsAllRunsSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRuns))]
    [NotifyPropertyChangedFor(nameof(ShowAllOption))]
    [NotifyPropertyChangedFor(nameof(TotalAttemptCount))]
    [NotifyPropertyChangedFor(nameof(SelectedLabel))]
    [NotifyPropertyChangedFor(nameof(SelectedBadgeText))]
    [NotifyPropertyChangedFor(nameof(ShowClearAllAttempts))]
    [NotifyPropertyChangedFor(nameof(ClearAttemptsHeader))]
    public partial int RunCount { get; set; }

    public IReadOnlyList<QuizRunSummary> Summaries => _summaries;

    public bool HasRuns => RunCount > 0;

    public bool ShowAllOption => RunCount >= 2;

    public Guid? EffectiveRunId => IsAllRunsSelected ? null : SelectedRunId;

    public bool HasSelectedRun => !IsAllRunsSelected && SelectedRun is not null;

    public QuizRunSummary? SelectedRun =>
        SelectedRunId is Guid id ? _summaries.FirstOrDefault(run => run.Id == id) : null;

    public int TotalAttemptCount => _summaries.Sum(run => run.AttemptCount);

    public string SelectedLabel
    {
        get
        {
            if (IsAllRunsSelected)
            {
                return "Все проведения";
            }

            return SelectedRun is { } run ? FormatLabel(run) : "Проведение";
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

    public bool ShowClearAllAttempts => !HasSelectedRun;

    public string ClearAttemptsHeader =>
        IsAllRunsSelected && ShowAllOption ? "Очистить все результаты…" : "Очистить результаты…";

    public void AttachCommands(ICommand selectCommand, ICommand startNewCommand)
    {
        _selectCommand = selectCommand;
        _startNewCommand = startNewCommand;
        _pickerSignature = string.Empty;
        RebuildPickerItems();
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
        RebuildPickerItems();
    }

    /// <summary>Drops all runs/selection (quiz switched, deselected, or tracking off).</summary>
    public void Reset()
    {
        _quizId = null;
        _summaries = [];
        SelectedRunId = null;
        IsAllRunsSelected = false;
        RunCount = 0;
        OnPropertyChanged(nameof(Summaries));
        RebuildPickerItems();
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

        RebuildPickerItems();
    }

    public QuizRunSummary? GetRun(Guid? runId) =>
        runId is Guid id ? _summaries.FirstOrDefault(run => run.Id == id) : null;

    public string LabelFor(Guid? runId) =>
        GetRun(runId) is { } run ? FormatLabel(run) : "Проведение";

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

    private void RebuildPickerItems()
    {
        var signature = BuildSignature();
        if (signature == _pickerSignature)
        {
            return;
        }

        _pickerSignature = signature;
        PickerItems.Clear();
        foreach (var run in _summaries)
        {
            PickerItems.Add(QuizRunMenuItemViewModel.Run(
                run,
                _selectCommand,
                isChecked: !IsAllRunsSelected && SelectedRunId == run.Id));
        }

        if (ShowAllOption)
        {
            PickerItems.Add(QuizRunMenuItemViewModel.Separator());
            PickerItems.Add(QuizRunMenuItemViewModel.AllRuns(
                TotalAttemptCount,
                _selectCommand,
                isChecked: IsAllRunsSelected));
        }

        if (PickerItems.Count > 0)
        {
            PickerItems.Add(QuizRunMenuItemViewModel.Separator());
        }

        PickerItems.Add(QuizRunMenuItemViewModel.NewRun(_startNewCommand));
    }

    private string BuildSignature()
    {
        var runs = string.Join(";", _summaries.Select(run =>
            $"{run.Id:N}|{run.Name}|{run.AttemptCount}|{run.IsActive}"));
        var commands = _selectCommand is null ? "0" : "1";
        return $"{_quizId:N}|{runs}|sel={SelectedRunId:N}|all={IsAllRunsSelected}|cmd={commands}";
    }
}
