using System.Text.Json;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Llm;

public sealed class FileLlmSettingsStore : ILlmSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _path;

    public FileLlmSettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public async Task<LlmSettings> Load(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_path))
        {
            return LlmSettings.Empty;
        }

        await using var stream = File.OpenRead(_path);
        var stored = await JsonSerializer.DeserializeAsync<StoredSettings>(stream, JsonOptions, cancellationToken);
        if (stored is null)
        {
            return LlmSettings.Empty;
        }

        return new LlmSettings(
            stored.BaseUrl ?? string.Empty,
            stored.ApiKey ?? string.Empty,
            stored.Model ?? string.Empty).Normalized();
    }

    public async Task Save(LlmSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var normalized = settings.Normalized();
        var stored = new StoredSettings
        {
            BaseUrl = normalized.BaseUrl,
            ApiKey = normalized.ApiKey,
            Model = normalized.Model
        };

        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, stored, JsonOptions, cancellationToken);
    }

    private sealed class StoredSettings
    {
        public string? BaseUrl { get; set; }

        public string? ApiKey { get; set; }

        public string? Model { get; set; }
    }
}
