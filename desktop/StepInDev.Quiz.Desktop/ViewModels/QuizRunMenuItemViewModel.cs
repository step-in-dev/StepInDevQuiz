using System.Windows.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// One item in the «Ещё» overflow flyout of the group strip: runs that do
/// not fit into the visible chips. Its command parameter is <see cref="RunId"/>.
/// Overflow items are never the selected run (selection is promoted into
/// the visible chips), so they carry no checked/radio state.
/// </summary>
public sealed class QuizRunMenuItemViewModel
{
    private QuizRunMenuItemViewModel(string header, Guid? runId, ICommand? command)
    {
        Header = header;
        RunId = runId;
        Command = command;
    }

    public string Header { get; }

    /// <summary>Run id passed to the select-by-id command.</summary>
    public Guid? RunId { get; }

    public ICommand? Command { get; }

    public static QuizRunMenuItemViewModel Run(
        QuizRunSummary run,
        ICommand? selectCommand)
    {
        var label = QuizRunsController.FormatLabel(run);
        var header = run.IsActive ? $"{label} ({run.AttemptCount}) • текущая" : $"{label} ({run.AttemptCount})";
        return new QuizRunMenuItemViewModel(header, run.Id, selectCommand);
    }
}
