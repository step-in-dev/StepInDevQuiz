using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GenerationPreferencesTests
{
    [Test]
    public void Empty_UsesGenerationDefaultsAndBuiltinMaterials()
    {
        Assert.That(GenerationPreferences.Empty.QuizMaterials, Is.EqualTo(BuiltInMaterialCatalog.DefaultSelections));
        Assert.That(GenerationPreferences.Empty.CrosswordMaterials, Is.EqualTo(BuiltInMaterialCatalog.DefaultSelections));
        Assert.That(GenerationPreferences.Empty.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.BuiltIn("stepindev") }));
        Assert.That(GenerationPreferences.Empty.Difficulty, Is.EqualTo(QuizGenerationService.DefaultDifficulty));
        Assert.That(GenerationPreferences.Empty.QuestionTypes, Is.EqualTo(QuizGenerationService.DefaultQuestionTypes));
        Assert.That(GenerationPreferences.Empty.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(GenerationPreferences.Empty.AssignPoints, Is.True);
        Assert.That(
            GenerationPreferences.Empty.CrosswordWordCount,
            Is.EqualTo(CrosswordLlmService.DefaultWordCount));
        Assert.That(GenerationPreferences.Empty.QuizPrompt, Is.Empty);
        Assert.That(GenerationPreferences.Empty.CrosswordWordsPrompt, Is.Empty);
        Assert.That(GenerationPreferences.Empty.CrosswordCluesPrompt, Is.Empty);
    }

    [Test]
    public void Normalized_TrimsMaterialsClampsCountAndMasksTypes()
    {
        var normalized = new GenerationPreferences(
            QuizGenerationDifficulty.Easy,
            QuizGenerationQuestionTypes.All | (QuizGenerationQuestionTypes)1024,
            99,
            AssignPoints: false,
            CrosswordWordCount: 99,
            QuizPrompt: "  дроби  ",
            CrosswordWordsPrompt: "  информатика  ",
            CrosswordCluesPrompt: "  5 класс  ")
        {
            QuizMaterials =
            [
                MaterialSelection.Folder("  /lessons/year7  "),
                MaterialSelection.BuiltIn(" stepindev "),
                MaterialSelection.Folder("/lessons/year7"),
                MaterialSelection.File("  "),
                null!
            ],
            CrosswordMaterials = [MaterialSelection.BuiltIn("programs-rb")]
        }.Normalized();

        Assert.That(normalized.QuizMaterials, Is.EqualTo(new[]
        {
            MaterialSelection.Folder("/lessons/year7"),
            MaterialSelection.BuiltIn("stepindev")
        }));
        Assert.That(normalized.CrosswordMaterials, Is.EqualTo(new[] { MaterialSelection.BuiltIn("programs-rb") }));
        Assert.That(normalized.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Easy));
        Assert.That(normalized.QuestionTypes, Is.EqualTo(QuizGenerationQuestionTypes.All));
        Assert.That(normalized.QuestionCount, Is.EqualTo(QuizGenerationService.MaxQuestionCount));
        Assert.That(normalized.AssignPoints, Is.False);
        Assert.That(normalized.CrosswordWordCount, Is.EqualTo(CrosswordLlmService.MaxWordCount));
        Assert.That(normalized.QuizPrompt, Is.EqualTo("дроби"));
        Assert.That(normalized.CrosswordWordsPrompt, Is.EqualTo("информатика"));
        Assert.That(normalized.CrosswordCluesPrompt, Is.EqualTo("5 класс"));
    }

    [Test]
    public void Normalized_TrailingSlashFolder_Deduplicates()
    {
        var normalized = new GenerationPreferences
        {
            QuizMaterials =
            [
                MaterialSelection.Folder("/lessons/year7"),
                MaterialSelection.Folder("/lessons/year7/")
            ]
        }.Normalized();

        Assert.That(normalized.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons/year7") }));
    }

    [Test]
    public void PathsEqual_RootAndCaseByPlatform()
    {
        Assert.That(MaterialSelection.PathsEqual("/", "/"), Is.True);
        Assert.That(MaterialSelection.PathsEqual("/lessons/", "/lessons"), Is.True);
        Assert.That(MaterialSelection.PathsEqual("/Lessons", "/lessons"), Is.EqualTo(OperatingSystem.IsWindows()));
        Assert.That(
            MaterialSelection.PathsEqual("C:\\docs\\a.txt", "C:/docs/a.txt"),
            Is.EqualTo(OperatingSystem.IsWindows()));
        Assert.That(MaterialSelection.PathsEqual(null, "/lessons"), Is.False);
    }

    [Test]
    public void Normalized_ExplicitEmptyMaterials_StaysEmpty()
    {
        var normalized = new GenerationPreferences
        {
            QuizMaterials = [],
            CrosswordMaterials = []
        }.Normalized();

        Assert.That(normalized.QuizMaterials, Is.Empty);
        Assert.That(normalized.CrosswordMaterials, Is.Empty);
    }

    [Test]
    public void Normalized_NonPositiveQuestionCount_UsesDefault()
    {
        var normalized = new GenerationPreferences(
            QuestionCount: 0).Normalized();

        Assert.That(normalized.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(normalized.CrosswordWordCount, Is.EqualTo(CrosswordLlmService.DefaultWordCount));
    }

    [Test]
    public void Normalized_NonPositiveCrosswordWordCount_UsesDefault()
    {
        var normalized = new GenerationPreferences(
            CrosswordWordCount: 0).Normalized();

        Assert.That(normalized.CrosswordWordCount, Is.EqualTo(CrosswordLlmService.DefaultWordCount));
    }

    [Test]
    public void Normalized_UndefinedDifficulty_UsesDefaultAndKeepsOtherFields()
    {
        var normalized = new GenerationPreferences(
            (QuizGenerationDifficulty)99,
            QuizGenerationQuestionTypes.OpenText,
            5,
            AssignPoints: false)
        {
            QuizMaterials = [MaterialSelection.Folder("/lessons/year7")]
        }.Normalized();

        Assert.That(normalized.Difficulty, Is.EqualTo(QuizGenerationService.DefaultDifficulty));
        Assert.That(normalized.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons/year7") }));
        Assert.That(normalized.QuestionTypes, Is.EqualTo(QuizGenerationQuestionTypes.OpenText));
        Assert.That(normalized.QuestionCount, Is.EqualTo(5));
        Assert.That(normalized.AssignPoints, Is.False);
    }

    [Test]
    public void Normalized_FormerMixedDifficulty_FallsBackToOnLevel()
    {
        var normalized = new GenerationPreferences(
            (QuizGenerationDifficulty)3).Normalized();

        Assert.That(normalized.Difficulty, Is.EqualTo(QuizGenerationDifficulty.OnLevel));
        Assert.That(QuizGenerationService.DefaultDifficulty, Is.EqualTo(QuizGenerationDifficulty.OnLevel));
    }
}
