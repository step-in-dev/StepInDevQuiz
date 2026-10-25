using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Settings;

public sealed class FileAppSettingsStore :
    ILlmSettingsStore,
    IGenerationPreferencesStore,
    IUiPreferencesStore,
    ITakingPreferencesStore,
    IMarkScalePreferencesStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly ConcurrentDictionary<string, object> PathGates = new(StringComparer.Ordinal);

    private readonly object _gate;
    private readonly string _path;

    public FileAppSettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
        _gate = PathGates.GetOrAdd(_path, static _ => new object());
    }

    Task<LlmSettings> ILlmSettingsStore.Load(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var stored = ReadDocument().Llm;
            if (stored is null)
            {
                return Task.FromResult(LlmSettings.Empty);
            }

            return Task.FromResult(new LlmSettings(
                stored.BaseUrl ?? string.Empty,
                stored.ApiKey ?? string.Empty,
                stored.Model ?? string.Empty).Normalized());
        }
    }

    Task<GenerationPreferences> IGenerationPreferencesStore.Load(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var stored = ReadDocument().Generation;
            if (stored is null)
            {
                return Task.FromResult(GenerationPreferences.Empty);
            }

            return Task.FromResult(
                new GenerationPreferences(
                    stored.MaterialsFolderPath ?? string.Empty,
                    stored.Difficulty ?? QuizGenerationService.DefaultDifficulty,
                    stored.QuestionTypes ?? QuizGenerationService.DefaultQuestionTypes,
                    stored.QuestionCount ?? QuizGenerationService.DefaultQuestionCount,
                    stored.AssignPoints ?? true).Normalized());
        }
    }

    Task<UiPreferences> IUiPreferencesStore.Load(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(ReadUiPreferences());
        }
    }

    Task<TakingPreferences> ITakingPreferencesStore.Load(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(ReadTakingPreferences());
        }
    }

    Task<MarkScalePreferences> IMarkScalePreferencesStore.Load(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(ReadMarkScalePreferences());
        }
    }

    public Task Save(LlmSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var document = ReadDocument();
            var normalized = settings.Normalized();
            document.Llm = new StoredLlmSettings
            {
                BaseUrl = normalized.BaseUrl,
                ApiKey = normalized.ApiKey,
                Model = normalized.Model
            };
            WriteDocument(document);
        }

        return Task.CompletedTask;
    }

    public Task Save(GenerationPreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var document = ReadDocument();
            var normalized = preferences.Normalized();
            document.Generation = new StoredGenerationPreferences
            {
                MaterialsFolderPath = normalized.MaterialsFolderPath,
                Difficulty = normalized.Difficulty,
                QuestionTypes = normalized.QuestionTypes,
                QuestionCount = normalized.QuestionCount,
                AssignPoints = normalized.AssignPoints
            };
            WriteDocument(document);
        }

        return Task.CompletedTask;
    }

    public Task Save(UiPreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            WriteUiPreferences(preferences.Normalized());
        }

        return Task.CompletedTask;
    }

    public Task Save(TakingPreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            WriteTakingPreferences(preferences.Normalized());
        }

        return Task.CompletedTask;
    }

    public Task Save(MarkScalePreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            WriteMarkScalePreferences(preferences.NormalizedAndValidated());
        }

        return Task.CompletedTask;
    }

    public Task<UiPreferences> Update(
        Func<UiPreferences, UiPreferences> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var updated = update(ReadUiPreferences()).Normalized();
            WriteUiPreferences(updated);
            return Task.FromResult(updated);
        }
    }

    public Task<TakingPreferences> Update(
        Func<TakingPreferences, TakingPreferences> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var updated = update(ReadTakingPreferences()).Normalized();
            WriteTakingPreferences(updated);
            return Task.FromResult(updated);
        }
    }

    public Task<MarkScalePreferences> Update(
        Func<MarkScalePreferences, MarkScalePreferences> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var updated = update(ReadMarkScalePreferences()).NormalizedAndValidated();
            WriteMarkScalePreferences(updated);
            return Task.FromResult(updated);
        }
    }

    private UiPreferences ReadUiPreferences()
    {
        var stored = ReadDocument().Ui;
        if (stored is null)
        {
            return UiPreferences.Empty;
        }

        return new UiPreferences(
            stored.TreePaneWidth ?? UiPreferences.DefaultTreePaneWidth,
            stored.Port ?? UiPreferences.DefaultPort,
            stored.StartWebServerOnLaunch ?? UiPreferences.DefaultStartWebServerOnLaunch,
            stored.WindowX,
            stored.WindowY,
            stored.WindowWidth,
            stored.WindowHeight,
            stored.WindowMaximized ?? false,
            stored.AttemptsNameColumnWidth ?? UiPreferences.DefaultAttemptsNameColumnWidth).Normalized();
    }

    private void WriteUiPreferences(UiPreferences preferences)
    {
        var document = ReadDocument();
        document.Ui = new StoredUiPreferences
        {
            TreePaneWidth = preferences.TreePaneWidth,
            Port = preferences.Port,
            StartWebServerOnLaunch = preferences.StartWebServerOnLaunch,
            WindowX = preferences.WindowX,
            WindowY = preferences.WindowY,
            WindowWidth = preferences.WindowWidth,
            WindowHeight = preferences.WindowHeight,
            WindowMaximized = preferences.WindowMaximized,
            AttemptsNameColumnWidth = preferences.AttemptsNameColumnWidth
        };
        WriteDocument(document);
    }

    private TakingPreferences ReadTakingPreferences()
    {
        var stored = ReadDocument().Taking;
        if (stored is null)
        {
            return TakingPreferences.Empty;
        }

        return new TakingPreferences(
            stored.CollectStudentInfo ?? TakingPreferences.DefaultCollectStudentInfo,
            stored.TimeLimitMinutes,
            stored.ForwardOnly ?? TakingPreferences.DefaultForwardOnly).Normalized();
    }

    private void WriteTakingPreferences(TakingPreferences preferences)
    {
        var document = ReadDocument();
        document.Taking = new StoredTakingPreferences
        {
            CollectStudentInfo = preferences.CollectStudentInfo,
            TimeLimitMinutes = preferences.TimeLimitMinutes,
            ForwardOnly = preferences.ForwardOnly
        };
        WriteDocument(document);
    }

    private MarkScalePreferences ReadMarkScalePreferences()
    {
        var stored = ReadDocument().MarkScale;
        if (stored is null)
        {
            return MarkScalePreferences.Empty;
        }

        var enabled = stored.Enabled ?? MarkScalePreferences.DefaultEnabled;

        // Missing bands section → factory defaults. Legacy min/max (no from) → ignore and use defaults.
        IReadOnlyList<MarkScaleBand> bands;
        if (stored.Bands is null)
        {
            bands = MarkScalePreferences.Empty.Bands;
        }
        else if (stored.Bands.Exists(band => band.From is null))
        {
            return MarkScalePreferences.Empty with { Enabled = enabled };
        }
        else
        {
            bands = stored.Bands
                .Select(band => new MarkScaleBand(
                    band.From!.Value,
                    band.Label ?? string.Empty))
                .ToArray();
        }

        var preferences = new MarkScalePreferences(enabled, bands).Normalized();

        // Hand-edited invalid / enabled-empty: fall back to factory defaults rather than crash on load.
        try
        {
            preferences.EnsureValidThresholds();
            preferences.EnsureBandsWhenEnabled();
            return preferences;
        }
        catch (InvalidOperationException)
        {
            return MarkScalePreferences.Empty with { Enabled = preferences.Enabled };
        }
    }

    private void WriteMarkScalePreferences(MarkScalePreferences preferences)
    {
        var document = ReadDocument();
        document.MarkScale = new StoredMarkScalePreferences
        {
            Enabled = preferences.Enabled,
            Bands = preferences.Bands
                .Select(band => new StoredMarkScaleBand
                {
                    From = band.FromPercentInclusive,
                    Label = band.Label
                })
                .ToList()
        };
        WriteDocument(document);
    }

    private StoredAppSettings ReadDocument()
    {
        if (!File.Exists(_path))
        {
            return new StoredAppSettings();
        }

        var json = File.ReadAllText(_path);
        return JsonSerializer.Deserialize<StoredAppSettings>(json, JsonOptions) ?? new StoredAppSettings();
    }

    private void WriteDocument(StoredAppSettings document)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(document, JsonOptions);
        File.WriteAllText(_path, json);
    }

    private sealed class StoredAppSettings
    {
        public StoredLlmSettings? Llm { get; set; }

        public StoredGenerationPreferences? Generation { get; set; }

        public StoredUiPreferences? Ui { get; set; }

        public StoredTakingPreferences? Taking { get; set; }

        public StoredMarkScalePreferences? MarkScale { get; set; }
    }

    private sealed class StoredLlmSettings
    {
        public string? BaseUrl { get; set; }

        public string? ApiKey { get; set; }

        public string? Model { get; set; }
    }

    private sealed class StoredGenerationPreferences
    {
        public string? MaterialsFolderPath { get; set; }

        public QuizGenerationDifficulty? Difficulty { get; set; }

        public QuizGenerationQuestionTypes? QuestionTypes { get; set; }

        public int? QuestionCount { get; set; }

        public bool? AssignPoints { get; set; }
    }

    private sealed class StoredUiPreferences
    {
        public double? TreePaneWidth { get; set; }

        public int? Port { get; set; }

        public bool? StartWebServerOnLaunch { get; set; }

        public double? WindowX { get; set; }

        public double? WindowY { get; set; }

        public double? WindowWidth { get; set; }

        public double? WindowHeight { get; set; }

        public bool? WindowMaximized { get; set; }

        public double? AttemptsNameColumnWidth { get; set; }
    }

    private sealed class StoredTakingPreferences
    {
        public bool? CollectStudentInfo { get; set; }

        public int? TimeLimitMinutes { get; set; }

        public bool? ForwardOnly { get; set; }
    }

    private sealed class StoredMarkScalePreferences
    {
        public bool? Enabled { get; set; }

        public List<StoredMarkScaleBand>? Bands { get; set; }
    }

    private sealed class StoredMarkScaleBand
    {
        public int? From { get; set; }

        public string? Label { get; set; }
    }
}
