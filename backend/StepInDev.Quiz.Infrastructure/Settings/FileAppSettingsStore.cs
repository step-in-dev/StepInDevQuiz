using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Settings;

public sealed partial class FileAppSettingsStore :
    ILlmSettingsStore,
    IGenerationPreferencesStore,
    IUiPreferencesStore,
    INewQuizDefaultsStore
{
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
            return Task.FromResult(ReadGenerationPreferences());
        }
    }

    public UiPreferences LoadUiPreferences()
    {
        lock (_gate)
        {
            return ReadUiPreferences();
        }
    }

    Task<UiPreferences> IUiPreferencesStore.Load(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(LoadUiPreferences());
    }

    Task<NewQuizDefaults> INewQuizDefaultsStore.Load(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(ReadNewQuizDefaults());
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
            WriteGenerationPreferences(preferences.Normalized());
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

    public Task Save(NewQuizDefaults defaults, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            WriteNewQuizDefaults(defaults.Normalized());
        }

        return Task.CompletedTask;
    }


    public Task<GenerationPreferences> Update(
        Func<GenerationPreferences, GenerationPreferences> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var updated = update(ReadGenerationPreferences()).Normalized();
            WriteGenerationPreferences(updated);
            return Task.FromResult(updated);
        }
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

    public Task<NewQuizDefaults> Update(
        Func<NewQuizDefaults, NewQuizDefaults> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var updated = update(ReadNewQuizDefaults()).Normalized();
            WriteNewQuizDefaults(updated);
            return Task.FromResult(updated);
        }
    }


    private GenerationPreferences ReadGenerationPreferences()
    {
        var stored = ReadDocument().Generation;
        if (stored is null)
        {
            return GenerationPreferences.Empty;
        }

        return new GenerationPreferences(
            stored.Difficulty ?? QuizGenerationService.DefaultDifficulty,
            stored.QuestionTypes ?? QuizGenerationService.DefaultQuestionTypes,
            stored.QuestionCount ?? QuizGenerationService.DefaultQuestionCount,
            stored.AssignPoints ?? true,
            stored.CrosswordWordCount ?? CrosswordLlmService.DefaultWordCount,
            stored.QuizPrompt ?? string.Empty,
            stored.CrosswordWordsPrompt ?? string.Empty,
            stored.CrosswordCluesPrompt ?? string.Empty)
        {
            QuizMaterials = StoredMaterialSelections.Resolve(stored.QuizMaterials, stored.MaterialsFolderPath),
            CrosswordMaterials = StoredMaterialSelections.Resolve(stored.CrosswordMaterials, stored.MaterialsFolderPath),
            AdditionalQuestionCount = stored.AdditionalQuestionCount
                ?? QuizGenerationService.DefaultAdditionalQuestionCount
        }.Normalized();
    }

    private void WriteGenerationPreferences(GenerationPreferences preferences)
    {
        var document = ReadDocument();
        document.Generation = new StoredGenerationPreferences
        {
            MaterialsFolderPath = null,
            QuizMaterials = StoredMaterialSelections.ToStored(preferences.QuizMaterials),
            CrosswordMaterials = StoredMaterialSelections.ToStored(preferences.CrosswordMaterials),
            Difficulty = preferences.Difficulty,
            QuestionTypes = preferences.QuestionTypes,
            QuestionCount = preferences.QuestionCount,
            AssignPoints = preferences.AssignPoints,
            CrosswordWordCount = preferences.CrosswordWordCount,
            QuizPrompt = preferences.QuizPrompt,
            CrosswordWordsPrompt = preferences.CrosswordWordsPrompt,
            CrosswordCluesPrompt = preferences.CrosswordCluesPrompt,
            AdditionalQuestionCount = preferences.AdditionalQuestionCount
        };
        WriteDocument(document);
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
            stored.AttemptsNameColumnWidth ?? UiPreferences.DefaultAttemptsNameColumnWidth,
            stored.QuizCollapsedFolderIds,
            stored.CrosswordCollapsedFolderIds,
            ParseSortOrder(stored.QuizSortOrder),
            ParseSortOrder(stored.CrosswordSortOrder),
            stored.TypingCollapsedFolderIds,
            ParseSortOrder(stored.TypingSortOrder)).Normalized();
    }

    private static LibrarySortOrder ParseSortOrder(string? value) =>
        Enum.TryParse(value, ignoreCase: true, out LibrarySortOrder parsed) && Enum.IsDefined(parsed)
            ? parsed
            : LibrarySortOrder.Title;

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
            AttemptsNameColumnWidth = preferences.AttemptsNameColumnWidth,
            QuizCollapsedFolderIds = ToStoredFolderIds(preferences.QuizCollapsedFolderIds),
            CrosswordCollapsedFolderIds = ToStoredFolderIds(preferences.CrosswordCollapsedFolderIds),
            QuizSortOrder = preferences.QuizSortOrder.ToString(),
            CrosswordSortOrder = preferences.CrosswordSortOrder.ToString(),
            TypingCollapsedFolderIds = ToStoredFolderIds(preferences.TypingCollapsedFolderIds),
            TypingSortOrder = preferences.TypingSortOrder.ToString()
        };
        WriteDocument(document);
    }

    private static List<Guid>? ToStoredFolderIds(IReadOnlyList<Guid>? ids) =>
        ids is { Count: > 0 } ? ids.ToList() : null;

    private NewQuizDefaults ReadNewQuizDefaults()
    {
        var stored = ReadDocument().NewQuiz;
        if (stored is null)
        {
            return NewQuizDefaults.Empty;
        }

        var mode = Enum.TryParse(stored.Mode, ignoreCase: true, out QuizMode parsed) && Enum.IsDefined(parsed)
            ? parsed
            : QuizMode.Control;
        var questionShuffle =
            Enum.TryParse(stored.QuestionShuffle, ignoreCase: true, out QuestionShuffle parsedShuffle)
            && Enum.IsDefined(parsedShuffle)
                ? parsedShuffle
                : QuestionShuffle.All;
        return new NewQuizDefaults(
            mode,
            stored.TimeLimitMinutes ?? QuizLimits.DefaultTimeLimitMinutes,
            questionShuffle).Normalized();
    }

    private void WriteNewQuizDefaults(NewQuizDefaults defaults)
    {
        var document = ReadDocument();
        document.NewQuiz = new StoredNewQuizDefaults
        {
            Mode = defaults.Mode.ToString(),
            TimeLimitMinutes = defaults.TimeLimitMinutes,
            QuestionShuffle = defaults.QuestionShuffle.ToString()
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
        return JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.StoredAppSettings)
            ?? new StoredAppSettings();
    }

    private void WriteDocument(StoredAppSettings document)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(document, AppSettingsJsonContext.Default.StoredAppSettings);
        File.WriteAllText(_path, json);
    }

    internal sealed class StoredAppSettings
    {
        public StoredLlmSettings? Llm { get; set; }

        public StoredGenerationPreferences? Generation { get; set; }

        public StoredUiPreferences? Ui { get; set; }

        public StoredNewQuizDefaults? NewQuiz { get; set; }
    }

    internal sealed class StoredLlmSettings
    {
        public string? BaseUrl { get; set; }

        public string? ApiKey { get; set; }

        public string? Model { get; set; }
    }

    internal sealed class StoredGenerationPreferences
    {
        public string? MaterialsFolderPath { get; set; }

        public List<StoredMaterialSelection>? QuizMaterials { get; set; }

        public List<StoredMaterialSelection>? CrosswordMaterials { get; set; }

        public QuizGenerationDifficulty? Difficulty { get; set; }

        public QuizGenerationQuestionTypes? QuestionTypes { get; set; }

        public int? QuestionCount { get; set; }

        public bool? AssignPoints { get; set; }

        public int? CrosswordWordCount { get; set; }

        public string? QuizPrompt { get; set; }

        public string? CrosswordWordsPrompt { get; set; }

        public string? CrosswordCluesPrompt { get; set; }

        public int? AdditionalQuestionCount { get; set; }
    }

    internal sealed class StoredUiPreferences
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

        public List<Guid>? QuizCollapsedFolderIds { get; set; }

        public List<Guid>? CrosswordCollapsedFolderIds { get; set; }

        public string? QuizSortOrder { get; set; }

        public string? CrosswordSortOrder { get; set; }

        public List<Guid>? TypingCollapsedFolderIds { get; set; }

        public string? TypingSortOrder { get; set; }
    }

    internal sealed class StoredNewQuizDefaults
    {
        public string? Mode { get; set; }

        public int? TimeLimitMinutes { get; set; }

        public string? QuestionShuffle { get; set; }
    }

    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonSerializable(typeof(StoredAppSettings))]
    internal sealed partial class AppSettingsJsonContext : JsonSerializerContext;
}
