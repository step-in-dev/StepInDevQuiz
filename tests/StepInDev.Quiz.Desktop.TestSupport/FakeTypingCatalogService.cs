using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeTypingCatalogService : ITypingCatalogService
{
    private TypingCatalogSettings _settings = new(
        JoinCode.Generate(),
        EnableRu: true,
        EnableEn: true,
        EnableBe: true,
        ShowBuiltIn: true,
        ShowCustom: false);

    public int UpdateCallCount { get; private set; }

    public bool FailNextGetSettings { get; set; }

    public bool FailUpdates { get; set; }

    public string UpdateFailureMessage { get; set; } = "Не удалось сохранить каталог.";

    public TypingCatalogSettings Settings => _settings;

    public Task<TypingCatalogSettings> GetSettings(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (FailNextGetSettings)
        {
            FailNextGetSettings = false;
            throw new IOException("Не удалось загрузить каталог.");
        }

        return Task.FromResult(_settings);
    }

    public Task UpdateSettings(
        UpdateTypingCatalogSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        UpdateCallCount++;
        if (FailUpdates)
        {
            throw new IOException(UpdateFailureMessage);
        }
        _settings = _settings with
        {
            EnableRu = request.EnableRu,
            EnableEn = request.EnableEn,
            EnableBe = request.EnableBe,
            ShowBuiltIn = request.ShowBuiltIn,
            ShowCustom = request.ShowCustom
        };
        return Task.CompletedTask;
    }

    public Task<string> RegenerateCode(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var code = JoinCode.Generate();
        _settings = _settings with { Code = code };
        return Task.FromResult(code);
    }
}
