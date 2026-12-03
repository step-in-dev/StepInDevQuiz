using System.Text.Json;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileAppSettingsStoreTests
{
    [Test]
    public async Task SaveAndLoad_RoundTripNormalizedLlmSettings()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        ILlmSettingsStore llm = store;

        try
        {
            await store.Save(new LlmSettings(
                "https://api.deepseek.com/v1/chat/completions/",
                " secret-key ",
                " deepseek-flash "));
            var loaded = await llm.Load();

            Assert.That(loaded.BaseUrl, Is.EqualTo("https://api.deepseek.com/v1"));
            Assert.That(loaded.ApiKey, Is.EqualTo("secret-key"));
            Assert.That(loaded.Model, Is.EqualTo("deepseek-flash"));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsMaterialsFolder()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        try
        {
            await store.Save(new GenerationPreferences("  /lessons/year7  "));
            var loaded = await generation.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
            Assert.That(loaded.Difficulty, Is.EqualTo(QuizGenerationService.DefaultDifficulty));
            Assert.That(loaded.QuestionTypes, Is.EqualTo(QuizGenerationService.DefaultQuestionTypes));
            Assert.That(loaded.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
            Assert.That(loaded.AssignPoints, Is.True);
            Assert.That(loaded.CrosswordWordCount, Is.EqualTo(CrosswordLlmService.DefaultWordCount));
            Assert.That(loaded.QuizPrompt, Is.Empty);
            Assert.That(loaded.CrosswordWordsPrompt, Is.Empty);
            Assert.That(loaded.CrosswordCluesPrompt, Is.Empty);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsGenerationOptions()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        try
        {
            await store.Save(new GenerationPreferences(
                "  /lessons/year7  ",
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.OpenText,
                7,
                AssignPoints: false,
                CrosswordWordCount: 12,
                QuizPrompt: "  дроби  ",
                CrosswordWordsPrompt: "  информатика  ",
                CrosswordCluesPrompt: "  5 класс  "));
            var loaded = await generation.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
            Assert.That(loaded.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Challenge));
            Assert.That(
                loaded.QuestionTypes,
                Is.EqualTo(QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.OpenText));
            Assert.That(loaded.QuestionCount, Is.EqualTo(7));
            Assert.That(loaded.AssignPoints, Is.False);
            Assert.That(loaded.CrosswordWordCount, Is.EqualTo(12));
            Assert.That(loaded.QuizPrompt, Is.EqualTo("дроби"));
            Assert.That(loaded.CrosswordWordsPrompt, Is.EqualTo("информатика"));
            Assert.That(loaded.CrosswordCluesPrompt, Is.EqualTo("5 класс"));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MaterialsOnlyJson_UsesGenerationDefaults()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(
            path,
            """
            {
              "generation": {
                "materialsFolderPath": "/lessons/year7"
              }
            }
            """);
        IGenerationPreferencesStore generation = new FileAppSettingsStore(path);

        try
        {
            var loaded = await generation.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
            Assert.That(loaded.Difficulty, Is.EqualTo(QuizGenerationService.DefaultDifficulty));
            Assert.That(loaded.QuestionTypes, Is.EqualTo(QuizGenerationService.DefaultQuestionTypes));
            Assert.That(loaded.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
            Assert.That(loaded.AssignPoints, Is.True);
            Assert.That(loaded.CrosswordWordCount, Is.EqualTo(CrosswordLlmService.DefaultWordCount));
            Assert.That(loaded.QuizPrompt, Is.Empty);
            Assert.That(loaded.CrosswordWordsPrompt, Is.Empty);
            Assert.That(loaded.CrosswordCluesPrompt, Is.Empty);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_UndefinedDifficulty_UsesDefaultAndKeepsOtherFields()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(
            path,
            """
            {
              "generation": {
                "materialsFolderPath": "/lessons/year7",
                "difficulty": 99,
                "questionTypes": 4,
                "questionCount": 5,
                "assignPoints": false
              }
            }
            """);
        IGenerationPreferencesStore generation = new FileAppSettingsStore(path);

        try
        {
            var loaded = await generation.Load();

            Assert.That(loaded.Difficulty, Is.EqualTo(QuizGenerationService.DefaultDifficulty));
            Assert.That(loaded.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
            Assert.That(loaded.QuestionTypes, Is.EqualTo(QuizGenerationQuestionTypes.OpenText));
            Assert.That(loaded.QuestionCount, Is.EqualTo(5));
            Assert.That(loaded.AssignPoints, Is.False);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Update_PatchesGenerationAndNormalizes()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        try
        {
            await store.Save(new GenerationPreferences(
                "/old",
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.OpenText,
                7,
                AssignPoints: false,
                CrosswordWordCount: 12,
                CrosswordWordsPrompt: "информатика"));
            var updated = await generation.Update(current => current with
            {
                MaterialsFolderPath = "  /lessons/year7  ",
                QuizPrompt = "  дроби  "
            });

            Assert.That(updated.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
            Assert.That(updated.QuizPrompt, Is.EqualTo("дроби"));
            Assert.That(updated.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Challenge));
            Assert.That(updated.QuestionCount, Is.EqualTo(7));
            Assert.That(updated.CrosswordWordCount, Is.EqualTo(12));
            Assert.That(updated.CrosswordWordsPrompt, Is.EqualTo("информатика"));

            var loaded = await generation.Load();
            Assert.That(loaded, Is.EqualTo(updated));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_EmptyPath_ClearsRememberedFolder()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        try
        {
            await store.Save(new GenerationPreferences("/lessons/year7"));
            await store.Save(GenerationPreferences.Empty);
            var loaded = await generation.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.Empty);
            Assert.That(loaded.AssignPoints, Is.True);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsTreePaneWidth()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(360, UiPreferences.DefaultPort));
            var loaded = await ui.Load();

            Assert.That(loaded.TreePaneWidth, Is.EqualTo(360));
            Assert.That(loaded.Port, Is.EqualTo(UiPreferences.DefaultPort));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsPort()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(280, 12345));
            var loaded = await ui.Load();

            Assert.That(loaded.TreePaneWidth, Is.EqualTo(280));
            Assert.That(loaded.Port, Is.EqualTo(12345));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsStartWebServerOnLaunch()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(280, 12345, StartWebServerOnLaunch: false));
            var loadedOff = await ui.Load();
            Assert.That(loadedOff.StartWebServerOnLaunch, Is.False);

            await store.Save(new UiPreferences(280, 12345, StartWebServerOnLaunch: true));
            var loadedOn = await ui.Load();
            Assert.That(loadedOn.StartWebServerOnLaunch, Is.True);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Update_PreservesOtherUiFieldsAcrossStoresOnSamePath()
    {
        var path = SettingsPath();
        var storeA = new FileAppSettingsStore(path);
        var storeB = new FileAppSettingsStore(path);

        try
        {
            await storeA.Save(new UiPreferences(280, 12345, StartWebServerOnLaunch: false));
            await storeA.Update(current => current with { TreePaneWidth = 360 });
            await storeB.Update(current => current with { Port = 22222 });

            var loaded = await ((IUiPreferencesStore)storeA).Load();
            Assert.That(loaded.TreePaneWidth, Is.EqualTo(360));
            Assert.That(loaded.Port, Is.EqualTo(22222));
            Assert.That(loaded.StartWebServerOnLaunch, Is.False);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MissingPort_FallsBackToDefault()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "ui": {
                "treePaneWidth": 300
              }
            }
            """);
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            var loaded = await ui.Load();

            Assert.That(loaded.TreePaneWidth, Is.EqualTo(300));
            Assert.That(loaded.Port, Is.EqualTo(UiPreferences.DefaultPort));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MissingStartWebServerOnLaunch_FallsBackToDefault()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "ui": {
                "treePaneWidth": 300,
                "port": 12345
              }
            }
            """);
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            var loaded = await ui.Load();

            Assert.That(loaded.TreePaneWidth, Is.EqualTo(300));
            Assert.That(loaded.Port, Is.EqualTo(12345));
            Assert.That(loaded.StartWebServerOnLaunch, Is.EqualTo(UiPreferences.DefaultStartWebServerOnLaunch));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_TreePaneWidth_ClampsToAllowedRange()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(10));
            Assert.That((await ui.Load()).TreePaneWidth, Is.EqualTo(UiPreferences.MinTreePaneWidth));

            await store.Save(new UiPreferences(5000));
            Assert.That((await ui.Load()).TreePaneWidth, Is.EqualTo(UiPreferences.MaxTreePaneWidth));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsAttemptsNameColumnWidth()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(
                UiPreferences.DefaultTreePaneWidth,
                AttemptsNameColumnWidth: 260));
            Assert.That((await ui.Load()).AttemptsNameColumnWidth, Is.EqualTo(260));

            await store.Update(current => current with { AttemptsNameColumnWidth = 140 });
            Assert.That((await ui.Load()).AttemptsNameColumnWidth, Is.EqualTo(140));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_AttemptsNameColumnWidth_ClampsToAllowedRange()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(
                UiPreferences.DefaultTreePaneWidth,
                AttemptsNameColumnWidth: 10));
            Assert.That(
                (await ui.Load()).AttemptsNameColumnWidth,
                Is.EqualTo(UiPreferences.MinAttemptsNameColumnWidth));

            await store.Save(new UiPreferences(
                UiPreferences.DefaultTreePaneWidth,
                AttemptsNameColumnWidth: 5000));
            Assert.That(
                (await ui.Load()).AttemptsNameColumnWidth,
                Is.EqualTo(UiPreferences.MaxAttemptsNameColumnWidth));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsCollapsedFolderIds()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;
        var quizA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var quizB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var crosswordA = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        try
        {
            await store.Save(new UiPreferences(
                UiPreferences.DefaultTreePaneWidth,
                QuizCollapsedFolderIds: [quizA, quizB],
                CrosswordCollapsedFolderIds: [crosswordA]));
            var loaded = await ui.Load();

            Assert.That(loaded.QuizCollapsedFolderIds, Is.EqualTo(new[] { quizA, quizB }));
            Assert.That(loaded.CrosswordCollapsedFolderIds, Is.EqualTo(new[] { crosswordA }));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Update_PortOrTreeWidth_LeavesCollapsedFolderIdsInPlace()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;
        var quizId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var crosswordId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        try
        {
            await store.Save(new UiPreferences(
                360,
                12345,
                QuizCollapsedFolderIds: [quizId],
                CrosswordCollapsedFolderIds: [crosswordId]));
            await store.Update(current => current with { Port = 22222 });
            await store.Update(current => current with { TreePaneWidth = 400 });

            var loaded = await ui.Load();
            Assert.That(loaded.Port, Is.EqualTo(22222));
            Assert.That(loaded.TreePaneWidth, Is.EqualTo(400));
            Assert.That(loaded.QuizCollapsedFolderIds, Is.EqualTo(new[] { quizId }));
            Assert.That(loaded.CrosswordCollapsedFolderIds, Is.EqualTo(new[] { crosswordId }));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MissingCollapsedFolderIds_UsesEmptyLists()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "ui": {
                "treePaneWidth": 300,
                "port": 12345
              }
            }
            """);
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            var loaded = await ui.Load();

            Assert.That(loaded.QuizCollapsedFolderIds, Is.Empty);
            Assert.That(loaded.CrosswordCollapsedFolderIds, Is.Empty);
            Assert.That(loaded, Is.EqualTo(new UiPreferences(300, 12345).Normalized()));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_EmptyCollapsedFolderIds_OmitsProperties()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);

        try
        {
            await store.Save(new UiPreferences(
                UiPreferences.DefaultTreePaneWidth,
                QuizCollapsedFolderIds: [Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")],
                CrosswordCollapsedFolderIds: [Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc")]));
            await store.Save(UiPreferences.Empty);

            var json = await File.ReadAllTextAsync(path);
            using var document = JsonDocument.Parse(json);
            var ui = document.RootElement.GetProperty("ui");

            Assert.That(ui.TryGetProperty("quizCollapsedFolderIds", out _), Is.False);
            Assert.That(ui.TryGetProperty("crosswordCollapsedFolderIds", out _), Is.False);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsWindowGeometry()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(
                280,
                12345,
                StartWebServerOnLaunch: false,
                WindowX: 120,
                WindowY: 80,
                WindowWidth: 1280,
                WindowHeight: 800,
                WindowMaximized: true));
            var loaded = await ui.Load();

            Assert.That(loaded.WindowX, Is.EqualTo(120));
            Assert.That(loaded.WindowY, Is.EqualTo(80));
            Assert.That(loaded.WindowWidth, Is.EqualTo(1280));
            Assert.That(loaded.WindowHeight, Is.EqualTo(800));
            Assert.That(loaded.WindowMaximized, Is.True);
            Assert.That(loaded.Port, Is.EqualTo(12345));
            Assert.That(loaded.StartWebServerOnLaunch, Is.False);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MissingWindowGeometry_LeavesUnset()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "ui": {
                "treePaneWidth": 300,
                "port": 12345
              }
            }
            """);
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            var loaded = await ui.Load();

            Assert.That(loaded.TreePaneWidth, Is.EqualTo(300));
            Assert.That(loaded.WindowX, Is.Null);
            Assert.That(loaded.WindowY, Is.Null);
            Assert.That(loaded.WindowWidth, Is.Null);
            Assert.That(loaded.WindowHeight, Is.Null);
            Assert.That(loaded.WindowMaximized, Is.False);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Update_WindowGeometry_PreservesOtherUiFields()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new UiPreferences(360, 12345, StartWebServerOnLaunch: false));
            await store.Update(current => current with
            {
                WindowX = 40,
                WindowY = 50,
                WindowWidth = 900,
                WindowHeight = 700,
                WindowMaximized = true
            });

            var loaded = await ui.Load();

            Assert.That(loaded.TreePaneWidth, Is.EqualTo(360));
            Assert.That(loaded.Port, Is.EqualTo(12345));
            Assert.That(loaded.StartWebServerOnLaunch, Is.False);
            Assert.That(loaded.WindowX, Is.EqualTo(40));
            Assert.That(loaded.WindowY, Is.EqualTo(50));
            Assert.That(loaded.WindowWidth, Is.EqualTo(900));
            Assert.That(loaded.WindowHeight, Is.EqualTo(700));
            Assert.That(loaded.WindowMaximized, Is.True);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_OneSection_LeavesTheOtherIntact()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        ILlmSettingsStore llm = store;
        IGenerationPreferencesStore generation = store;
        IUiPreferencesStore ui = store;

        try
        {
            await store.Save(new LlmSettings("https://api.deepseek.com", "secret-key", "deepseek-flash"));
            await store.Save(new GenerationPreferences("/lessons/year7"));
            await store.Save(new UiPreferences(320));
            await store.Save(new LlmSettings("https://openrouter.ai/api/v1", "other-key", "other-model"));

            var loadedLlm = await llm.Load();
            var loadedGeneration = await generation.Load();
            var loadedUi = await ui.Load();

            Assert.That(loadedLlm.BaseUrl, Is.EqualTo("https://openrouter.ai/api/v1"));
            Assert.That(loadedLlm.ApiKey, Is.EqualTo("other-key"));
            Assert.That(loadedLlm.Model, Is.EqualTo("other-model"));
            Assert.That(loadedGeneration.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
            Assert.That(loadedUi.TreePaneWidth, Is.EqualTo(320));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MissingFile_ReturnsEmptySettingsAndPreferences()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "missing.json");
        var store = new FileAppSettingsStore(path);
        ILlmSettingsStore llm = store;
        IGenerationPreferencesStore generation = store;
        IUiPreferencesStore ui = store;
        INewQuizDefaultsStore newQuiz = store;

        var loadedLlm = await llm.Load();
        var loadedGeneration = await generation.Load();
        var loadedUi = await ui.Load();
        var loadedNewQuiz = await newQuiz.Load();

        Assert.That(loadedLlm, Is.EqualTo(LlmSettings.Empty));
        Assert.That(loadedGeneration, Is.EqualTo(GenerationPreferences.Empty));
        Assert.That(loadedUi, Is.EqualTo(UiPreferences.Empty));
        Assert.That(loadedNewQuiz, Is.EqualTo(NewQuizDefaults.Empty));
    }



    [Test]
    public async Task SaveAndLoad_RoundTripsNewQuizDefaults()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        INewQuizDefaultsStore newQuiz = store;

        try
        {
            await store.Save(new NewQuizDefaults(QuizMode.Control, 25, QuestionShuffle.ByPoints));
            var loaded = await newQuiz.Load();

            Assert.That(loaded.Mode, Is.EqualTo(QuizMode.Control));
            Assert.That(loaded.TimeLimitMinutes, Is.EqualTo(25));
            Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.ByPoints));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsPracticeMode()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        INewQuizDefaultsStore newQuiz = store;

        try
        {
            await store.Save(new NewQuizDefaults(QuizMode.Practice, 30, QuestionShuffle.None));
            var loaded = await newQuiz.Load();

            Assert.That(loaded.Mode, Is.EqualTo(QuizMode.Practice));
            Assert.That(loaded.TimeLimitMinutes, Is.EqualTo(30));
            Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.None));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MissingQuestionShuffle_FallsBackToAll()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "newQuiz": {
                "mode": "Control",
                "timeLimitMinutes": 15
              }
            }
            """);
        INewQuizDefaultsStore newQuiz = new FileAppSettingsStore(path);

        try
        {
            var loaded = await newQuiz.Load();

            Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
            Assert.That(loaded.TimeLimitMinutes, Is.EqualTo(15));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_UnknownQuestionShuffle_FallsBackToAll()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "newQuiz": {
                "mode": "Control",
                "timeLimitMinutes": 12,
                "questionShuffle": "Random"
              }
            }
            """);
        INewQuizDefaultsStore newQuiz = new FileAppSettingsStore(path);

        try
        {
            var loaded = await newQuiz.Load();

            Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
            Assert.That(loaded.TimeLimitMinutes, Is.EqualTo(12));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_LegacyTakingSection_Ignored()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "taking": {
                "collectStudentInfo": false,
                "timeLimitMinutes": 20
              }
            }
            """);
        INewQuizDefaultsStore newQuiz = new FileAppSettingsStore(path);

        try
        {
            var loaded = await newQuiz.Load();

            Assert.That(loaded, Is.EqualTo(NewQuizDefaults.Empty));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_UnknownModeString_FallsBackToControl()
    {
        var path = SettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "newQuiz": {
                "mode": "Exam",
                "timeLimitMinutes": 15
              }
            }
            """);
        INewQuizDefaultsStore newQuiz = new FileAppSettingsStore(path);

        try
        {
            var loaded = await newQuiz.Load();

            Assert.That(loaded.Mode, Is.EqualTo(QuizMode.Control));
            Assert.That(loaded.TimeLimitMinutes, Is.EqualTo(15));
            Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.All));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_NewQuizDefaults_WritesModeAsStringWithoutStringifyingGenerationEnums()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);

        try
        {
            await store.Save(new GenerationPreferences(
                "/lessons",
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.OpenText,
                8,
                true));
            await store.Save(new NewQuizDefaults(QuizMode.Practice, 20, QuestionShuffle.ByPoints));

            var json = await File.ReadAllTextAsync(path);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            Assert.That(root.GetProperty("newQuiz").GetProperty("mode").GetString(), Is.EqualTo("Practice"));
            Assert.That(root.GetProperty("newQuiz").GetProperty("questionShuffle").GetString(), Is.EqualTo("ByPoints"));
            Assert.That(root.GetProperty("generation").GetProperty("difficulty").GetInt32(), Is.EqualTo((int)QuizGenerationDifficulty.Challenge));
            Assert.That(
                root.GetProperty("generation").GetProperty("questionTypes").GetInt32(),
                Is.EqualTo((int)(QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.OpenText)));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    private static string SettingsPath() =>
        Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "settings.json");

    private static void DeleteDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is not null && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
