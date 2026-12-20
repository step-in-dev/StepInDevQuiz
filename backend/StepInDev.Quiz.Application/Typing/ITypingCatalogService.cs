namespace StepInDev.Quiz.Application.Typing;

public interface ITypingCatalogService
{
    Task<TypingCatalogSettings> GetSettings(CancellationToken cancellationToken = default);

    Task UpdateSettings(
        UpdateTypingCatalogSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<string> RegenerateCode(CancellationToken cancellationToken = default);
}
