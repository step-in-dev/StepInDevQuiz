using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingCatalogService : ITypingCatalogService
{
    private readonly ITypingTextRepository _repository;
    private readonly IJoinCodeService _joinCodes;
    private readonly TimeProvider _timeProvider;

    public TypingCatalogService(
        ITypingTextRepository repository,
        IJoinCodeService joinCodes,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _joinCodes = joinCodes;
        _timeProvider = timeProvider;
    }

    public async Task<TypingCatalogSettings> GetSettings(CancellationToken cancellationToken = default)
    {
        var config = await EnsureConfig(cancellationToken);
        return ToSettings(config);
    }

    public async Task UpdateSettings(
        UpdateTypingCatalogSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var config = await EnsureConfig(cancellationToken);
        config.Update(
            request.EnableRu,
            request.EnableEn,
            request.EnableBe,
            request.ShowBuiltIn,
            request.ShowCustom,
            _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task<string> RegenerateCode(CancellationToken cancellationToken = default)
    {
        var config = await EnsureConfig(cancellationToken);
        var code = await _joinCodes.GenerateUnique(cancellationToken: cancellationToken);
        config.SetCode(code, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
        return config.Code;
    }

    internal async Task<TypingCatalogConfig> EnsureConfig(CancellationToken cancellationToken)
    {
        var existing = await _repository.GetCatalogConfig(cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var code = await _joinCodes.GenerateUnique(cancellationToken: cancellationToken);
        var created = TypingCatalogConfig.CreateDefault(code, _timeProvider);
        try
        {
            await _repository.AddCatalogConfig(created, cancellationToken);
            return created;
        }
        catch (InvalidTypingTextException)
        {
            var existingAfterRace = await _repository.GetCatalogConfig(cancellationToken);
            if (existingAfterRace is not null)
            {
                return existingAfterRace;
            }

            throw;
        }
    }

    private static TypingCatalogSettings ToSettings(TypingCatalogConfig config) =>
        new(
            config.Code,
            config.EnableRu,
            config.EnableEn,
            config.EnableBe,
            config.ShowBuiltIn,
            config.ShowCustom);
}
