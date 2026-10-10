namespace StepInDev.Quiz.Application.Quizzes;

public interface IUiPreferencesStore
{
    Task<UiPreferences> Load(CancellationToken cancellationToken = default);

    Task Save(UiPreferences preferences, CancellationToken cancellationToken = default);
}
