namespace StepInDev.Quiz.Application.Quizzes;

public interface IMarkScalePreferencesStore
{
    Task<MarkScalePreferences> Load(CancellationToken cancellationToken = default);

    Task Save(MarkScalePreferences preferences, CancellationToken cancellationToken = default);

    Task<MarkScalePreferences> Update(
        Func<MarkScalePreferences, MarkScalePreferences> update,
        CancellationToken cancellationToken = default);
}
