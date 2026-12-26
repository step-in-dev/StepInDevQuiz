using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Attempts;
using StepInDev.Quiz.Application.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingAttemptsPanelViewModel
    : AttemptsPanelViewModelBase<TypingTextEditorViewModel, TypingAttemptRowViewModel>
{
    public TypingAttemptsPanelViewModel(MainViewModel shell, Func<TypingTextEditorViewModel?> selectedEditor)
        : base(shell, selectedEditor, "Выберите текст.")
    {
        StartPolling();
    }

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    protected override string FormatClearAttemptsConfirmMessage(int count) =>
        $"Удалить все результаты по этому тексту ({count})?";

    protected override Guid? ResolveOwnerId(TypingTextEditorViewModel? editor) =>
        editor is { IsCustom: true } custom ? custom.Id : null;

    protected override async Task<bool> LoadTrackingEnabledAsync(
        TypingTextEditorViewModel editor,
        CancellationToken cancellationToken)
    {
        var taking = await Shell.Services.For<ITypingAttemptService>().UseAsync(service =>
            service.GetTakingSettings(editor.Code, cancellationToken));
        return !taking.Practice;
    }

    protected override async Task<(IReadOnlyList<IAttemptRunSummary> Runs, DateTimeOffset? LastAttemptAt)>
        LoadRunsOverviewAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var overview = await Shell.Services.For<ITypingRunService>().UseAsync(service =>
            service.ListByTextId(ownerId, cancellationToken));
        return (overview.Runs, overview.TextLastAttemptAt);
    }

    protected override async Task LoadAndSyncSummariesAsync(
        Guid ownerId,
        int generation,
        CancellationToken cancellationToken)
    {
        var summaries = await Shell.Services.For<ITypingAttemptService>().UseAsync(service =>
            service.ListByTextId(ownerId, RunsController.EffectiveRunId, cancellationToken));
        SyncAttempts(
            summaries,
            generation,
            ownerId,
            new AttemptRowAdapter<TypingAttemptSummary>(
                summary => summary.Id,
                summary => summary.RunId,
                summary => summary.OpenedAt,
                (existing, summary) => existing.Matches(summary) || existing.TryApplyOpenedProgress(summary),
                summary => new TypingAttemptRowViewModel(summary)));
    }

    protected override void SyncOwnerLastAttemptAt(Guid ownerId, DateTimeOffset? lastAttemptAt) =>
        Shell.TypingWorkspace.SyncTextLastAttemptAt(ownerId, lastAttemptAt);

    protected override void OnAttemptsClearedUnlocked() => SummaryText = string.Empty;

    protected override void OnAfterSyncUnlocked() => SummaryText = FormatSummaryText();

    protected override async Task<IAttemptRunSummary> StartNewRunServiceAsync(
        Guid ownerId,
        string? name,
        CancellationToken cancellationToken) =>
        await Shell.Services.For<ITypingRunService>().UseAsync(service =>
            service.StartNewRun(ownerId, name, cancellationToken));

    protected override Task RenameRunServiceAsync(
        Guid runId,
        string name,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingRunService>().UseAsync(service =>
            service.RenameRun(runId, name, cancellationToken));

    protected override Task SetActiveRunServiceAsync(
        Guid runId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingRunService>().UseAsync(service =>
            service.SetActiveRun(runId, cancellationToken));

    protected override Task DeleteRunServiceAsync(
        Guid runId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingRunService>().UseAsync(service =>
            service.DeleteRun(runId, cancellationToken));

    protected override Task<int> MoveAttemptsServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingRunService>().UseAsync(service =>
            service.MoveAttempts(attemptIds, targetRunId, cancellationToken));

    protected override async Task<(IAttemptRunSummary NewRun, int MovedCount)> MoveAttemptsToNewRunServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        string? name,
        CancellationToken cancellationToken)
    {
        var result = await Shell.Services.For<ITypingRunService>().UseAsync(service =>
            service.MoveAttemptsToNewRun(attemptIds, name, cancellationToken));
        return (result.NewRun, result.MovedCount);
    }

    protected override Task RenameAttemptServiceAsync(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingAttemptService>().UseAsync(service =>
            service.RenameAttempt(attemptId, fullName, cancellationToken));

    protected override Task DeleteAttemptServiceAsync(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingAttemptService>().UseAsync(service =>
            service.DeleteAttempt(attemptId, cancellationToken));

    protected override Task DeleteAttemptsServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingAttemptService>().UseAsync(service =>
            service.DeleteAttempts(attemptIds, cancellationToken));

    protected override Task DeleteAllAttemptsServiceAsync(
        Guid ownerId,
        CancellationToken cancellationToken) =>
        Shell.Services.For<ITypingAttemptService>().UseAsync(service =>
            service.DeleteByTextId(ownerId, cancellationToken));

    private string FormatSummaryText()
    {
        if (Attempts.Count == 0)
        {
            return string.Empty;
        }

        var submitted = Attempts.Where(row => row.IsSubmitted).ToList();
        if (submitted.Count == 0)
        {
            return $"Завершили: 0 из {Attempts.Count}";
        }

        var scored = submitted
            .Where(row => row.Cpm.HasValue && row.Accuracy.HasValue)
            .ToList();
        if (scored.Count == 0)
        {
            return $"Завершили: {submitted.Count} из {Attempts.Count}";
        }

        var avgCpm = (int)Math.Round(
            scored.Average(row => row.Cpm!.Value),
            MidpointRounding.AwayFromZero);
        var avgAcc = Math.Round(
            scored.Average(row => row.Accuracy!.Value),
            1,
            MidpointRounding.AwayFromZero);
        return string.Create(
            CultureInfo.CurrentCulture,
            $"Завершили: {submitted.Count} из {Attempts.Count} · Средняя: {avgCpm} зн/мин · {avgAcc:0.#}%");
    }
}
