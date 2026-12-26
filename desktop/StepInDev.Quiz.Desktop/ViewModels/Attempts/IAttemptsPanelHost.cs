using System.Windows.Input;

namespace StepInDev.Quiz.Desktop.ViewModels;

public interface IAttemptRowItem
{
    Guid Id { get; }
    Guid RunId { get; }
    string FullName { get; }
    bool IsSelected { get; set; }
    bool IsAlternateRow { get; set; }
    string? RunLabel { get; set; }
    bool ShowRunGroupHeader { get; set; }
    string? RunGroupHeaderText { get; set; }
    bool IsRunGroupActive { get; set; }
}

public interface IAttemptsPanelHost
{
    QuizRunsController RunsController { get; }
    QuizAttemptSelectionController Selection { get; }
    double NameColumnWidth { get; set; }

    ICommand SelectRunByIdCommand { get; }
    ICommand SelectActiveRunCommand { get; }
    ICommand StartNewRunCommand { get; }
    ICommand RenameRunCommand { get; }
    ICommand SetActiveRunCommand { get; }
    ICommand DeleteRunCommand { get; }
    ICommand ClearSelectionCommand { get; }
    ICommand DeleteSelectedAttemptsCommand { get; }

    IReadOnlyList<IAttemptRowItem> ResolveActionRows(IAttemptRowItem? pivot);
    IReadOnlyList<QuizRunOptionViewModel> GetMoveTargetsFor(IReadOnlyList<IAttemptRowItem> rows);
    Task MoveAttemptsToRunAsync(IReadOnlyList<Guid> attemptIds, Guid targetRunId);
    Task MoveAttemptsToNewRunAsync(IReadOnlyList<Guid> attemptIds, string? name);
}
