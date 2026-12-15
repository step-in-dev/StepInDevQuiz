using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CreateVariantViewModel : LlmGenerationDialogViewModel
{
    private readonly Guid _quizId;

    public CreateVariantViewModel(MainViewModel shell, Guid quizId, string sourceTitle)
        : base(shell)
    {
        _quizId = quizId;
        SourceTitle = string.IsNullOrWhiteSpace(sourceTitle) ? "Без названия" : sourceTitle.Trim();
    }

    internal Func<Guid, IReadOnlyList<MaterialSelection>?, IProgress<LlmToolActivity>?, CancellationToken, Task>? CreateOverride { get; set; }

    public async Task LoadAsync() =>
        await LoadPreferencesAsync(preferences => Materials.SetSelections(preferences.QuizMaterials));

    [ObservableProperty]
    public partial string SourceTitle { get; set; }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private Task CreateAsync() =>
        RunOperationAsync("Создание варианта…", async (toolProgress, cancellationToken) =>
        {
            if (!await RememberPreferencesAsync(current => current with { QuizMaterials = SelectedMaterials }))
            {
                return false;
            }

            if (CreateOverride is not null)
            {
                await CreateOverride(_quizId, SelectedMaterials, toolProgress, cancellationToken);
            }
            else
            {
                await Shell.CreateVariantAndOpenAsync(_quizId, SelectedMaterials, toolProgress, cancellationToken);
            }

            return true;
        });

    protected override void NotifyBusyDependentCommands() => CreateCommand.NotifyCanExecuteChanged();

    private bool CanCreate() => !IsBusy;
}
