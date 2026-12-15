using System.Text.Json;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileAppSettingsStoreMaterialsTests
{
    [Test]
    public async Task Load_MissingFile_DefaultsBothListsToStepInDev()
    {
        using var temp = new TempDirectory();
        IGenerationPreferencesStore generation = new FileAppSettingsStore(temp.File("settings.json"));

        var loaded = await generation.Load();

        Assert.That(loaded.QuizMaterials, Is.EqualTo(BuiltInMaterialCatalog.DefaultSelections));
        Assert.That(loaded.CrosswordMaterials, Is.EqualTo(BuiltInMaterialCatalog.DefaultSelections));
    }

    [Test]
    public async Task Save_ExplicitEmptyLists_PersistAsEmptyWithoutReverting()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        await store.Save(new GenerationPreferences { QuizMaterials = [], CrosswordMaterials = [] });
        var loaded = await generation.Load();

        Assert.That(loaded.QuizMaterials, Is.Empty);
        Assert.That(loaded.CrosswordMaterials, Is.Empty);

        var json = await File.ReadAllTextAsync(path);
        using var document = JsonDocument.Parse(json);
        var section = document.RootElement.GetProperty("generation");
        Assert.That(section.GetProperty("quizMaterials").GetArrayLength(), Is.EqualTo(0));
        Assert.That(section.GetProperty("crosswordMaterials").GetArrayLength(), Is.EqualTo(0));
        Assert.That(section.TryGetProperty("materialsFolderPath", out _), Is.False);
    }

    [Test]
    public async Task SaveAndLoad_QuizAndCrosswordMaterialsAreIndependent()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        await store.Save(new GenerationPreferences
        {
            QuizMaterials = [MaterialSelection.BuiltIn("programs-rb"), MaterialSelection.File("/tmp/quiz.txt")],
            CrosswordMaterials = [MaterialSelection.Folder("/tmp/cross")]
        });
        var loaded = await generation.Load();

        Assert.That(loaded.QuizMaterials, Is.EqualTo(new[]
        {
            MaterialSelection.BuiltIn("programs-rb"),
            MaterialSelection.File("/tmp/quiz.txt")
        }));
        Assert.That(loaded.CrosswordMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/tmp/cross") }));

        var json = await File.ReadAllTextAsync(path);
        using var document = JsonDocument.Parse(json);
        var quiz = document.RootElement.GetProperty("generation").GetProperty("quizMaterials")[0];
        Assert.That(quiz.GetProperty("kind").GetString(), Is.EqualTo("builtin"));
        Assert.That(quiz.GetProperty("value").GetString(), Is.EqualTo("programs-rb"));
    }

    [Test]
    public async Task Load_LegacyFolder_MigratesIntoBothLists()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            { "generation": { "materialsFolderPath": "  /lessons/legacy  " } }
            """);
        IGenerationPreferencesStore generation = new FileAppSettingsStore(path);

        var loaded = await generation.Load();

        Assert.That(loaded.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons/legacy") }));
        Assert.That(loaded.CrosswordMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons/legacy") }));
    }

    [Test]
    public async Task Load_NewQuizListPresent_CrosswordStillMigratesFromLegacy()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "generation": {
                "materialsFolderPath": "/lessons/legacy",
                "quizMaterials": [{ "kind": "builtin", "value": "stepindev" }]
              }
            }
            """);
        IGenerationPreferencesStore generation = new FileAppSettingsStore(path);

        var loaded = await generation.Load();

        Assert.That(loaded.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.BuiltIn("stepindev") }));
        Assert.That(loaded.CrosswordMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons/legacy") }));
    }

    [Test]
    public async Task Load_UnknownStoredKindsAreDropped()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, """
            {
              "generation": {
                "quizMaterials": [
                  { "kind": "weird", "value": "x" },
                  { "kind": "file", "value": " /tmp/ok.txt " },
                  { "kind": "folder", "value": " " }
                ],
                "crosswordMaterials": []
              }
            }
            """);
        IGenerationPreferencesStore generation = new FileAppSettingsStore(path);

        var loaded = await generation.Load();

        Assert.That(loaded.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.File("/tmp/ok.txt") }));
        Assert.That(loaded.CrosswordMaterials, Is.Empty);
    }
}
