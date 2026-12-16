using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GenerationPreferencesAdditionalCountTests
{
    [Test]
    public void AdditionalQuestionCount_DefaultsToFive()
    {
        Assert.That(
            GenerationPreferences.Empty.AdditionalQuestionCount,
            Is.EqualTo(QuizGenerationService.DefaultAdditionalQuestionCount));
        Assert.That(QuizGenerationService.DefaultAdditionalQuestionCount, Is.EqualTo(5));
    }

    [Test]
    public void Normalized_ClampsAdditionalQuestionCount()
    {
        Assert.That(
            new GenerationPreferences { AdditionalQuestionCount = 0 }.Normalized().AdditionalQuestionCount,
            Is.EqualTo(QuizGenerationService.DefaultAdditionalQuestionCount));
        Assert.That(
            new GenerationPreferences { AdditionalQuestionCount = -3 }.Normalized().AdditionalQuestionCount,
            Is.EqualTo(QuizGenerationService.DefaultAdditionalQuestionCount));
        Assert.That(
            new GenerationPreferences { AdditionalQuestionCount = 99 }.Normalized().AdditionalQuestionCount,
            Is.EqualTo(QuizGenerationService.MaxQuestionCount));
        Assert.That(
            new GenerationPreferences { AdditionalQuestionCount = 7 }.Normalized().AdditionalQuestionCount,
            Is.EqualTo(7));
    }

    [Test]
    public void EqualsAndGetHashCode_IncludeAdditionalQuestionCount()
    {
        var left = new GenerationPreferences { AdditionalQuestionCount = 7 };
        var same = new GenerationPreferences { AdditionalQuestionCount = 7 };
        var different = new GenerationPreferences { AdditionalQuestionCount = 8 };

        Assert.That(left, Is.EqualTo(same));
        Assert.That(left.GetHashCode(), Is.EqualTo(same.GetHashCode()));
        Assert.That(left, Is.Not.EqualTo(different));
    }

    [Test]
    public async Task FileAppSettingsStore_RoundTripsAdditionalQuestionCount()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        await store.Save(new GenerationPreferences(QuestionCount: 10, QuizPrompt: "дроби")
        {
            AdditionalQuestionCount = 7
        });
        var loaded = await generation.Load();

        Assert.That(loaded.AdditionalQuestionCount, Is.EqualTo(7));
        Assert.That(loaded.QuestionCount, Is.EqualTo(10));
        Assert.That(loaded.QuizPrompt, Is.EqualTo("дроби"));
    }

    [Test]
    public async Task FileAppSettingsStore_MissingAdditionalQuestionCount_DefaultsToFive()
    {
        using var temp = new TempDirectory();
        var path = temp.File("settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(
            path,
            """
            {
              "generation": {
                "questionCount": 10,
                "quizPrompt": "дроби"
              }
            }
            """);
        IGenerationPreferencesStore generation = new FileAppSettingsStore(path);

        var loaded = await generation.Load();

        Assert.That(loaded.AdditionalQuestionCount, Is.EqualTo(QuizGenerationService.DefaultAdditionalQuestionCount));
        Assert.That(loaded.QuestionCount, Is.EqualTo(10));
        Assert.That(loaded.QuizPrompt, Is.EqualTo("дроби"));
    }
}
