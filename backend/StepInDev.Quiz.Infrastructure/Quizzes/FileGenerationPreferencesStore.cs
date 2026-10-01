using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Quizzes;

public sealed class FileGenerationPreferencesStore : IGenerationPreferencesStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _path;

    public FileGenerationPreferencesStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public async Task<GenerationPreferences> Load(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_path))
        {
            return GenerationPreferences.Empty;
        }

        await using var stream = File.OpenRead(_path);
        var stored = await JsonSerializer.DeserializeAsync<StoredPreferences>(stream, JsonOptions, cancellationToken);
        if (stored is null)
        {
            return GenerationPreferences.Empty;
        }

        return new GenerationPreferences(stored.MaterialsFolderPath ?? string.Empty).Normalized();
    }

    public async Task Save(GenerationPreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var normalized = preferences.Normalized();
        var stored = new StoredPreferences
        {
            MaterialsFolderPath = normalized.MaterialsFolderPath
        };

        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, stored, JsonOptions, cancellationToken);
    }

    private sealed class StoredPreferences
    {
        public string? MaterialsFolderPath { get; set; }
    }
}
