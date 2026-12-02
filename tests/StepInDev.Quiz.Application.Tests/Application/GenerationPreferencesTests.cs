using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GenerationPreferencesTests
{
    [Test]
    public void Empty_UsesGenerationDefaults()
    {
        Assert.That(GenerationPreferences.Empty.MaterialsFolderPath, Is.Empty);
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
    public void Normalized_TrimsFolderClampsCountAndMasksTypes()
    {
        var normalized = new GenerationPreferences(
            "  /lessons/year7  ",
            QuizGenerationDifficulty.Easy,
            QuizGenerationQuestionTypes.All | (QuizGenerationQuestionTypes)1024,
            99,
            AssignPoints: false,
            CrosswordWordCount: 99,
            QuizPrompt: "  дроби  ",
            CrosswordWordsPrompt: "  информатика  ",
            CrosswordCluesPrompt: "  5 класс  ").Normalized();

        Assert.That(normalized.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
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
    public void Normalized_NonPositiveQuestionCount_UsesDefault()
    {
        var normalized = new GenerationPreferences(
            string.Empty,
            QuestionCount: 0).Normalized();

        Assert.That(normalized.QuestionCount, Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(normalized.CrosswordWordCount, Is.EqualTo(CrosswordLlmService.DefaultWordCount));
    }

    [Test]
    public void Normalized_NonPositiveCrosswordWordCount_UsesDefault()
    {
        var normalized = new GenerationPreferences(
            string.Empty,
            CrosswordWordCount: 0).Normalized();

        Assert.That(normalized.CrosswordWordCount, Is.EqualTo(CrosswordLlmService.DefaultWordCount));
    }

    [Test]
    public void Normalized_UndefinedDifficulty_UsesDefault()
    {
        var normalized = new GenerationPreferences(
            "/lessons/year7",
            (QuizGenerationDifficulty)99,
            QuizGenerationQuestionTypes.OpenText,
            5,
            AssignPoints: false).Normalized();

        Assert.That(normalized.Difficulty, Is.EqualTo(QuizGenerationService.DefaultDifficulty));
        Assert.That(normalized.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
        Assert.That(normalized.QuestionTypes, Is.EqualTo(QuizGenerationQuestionTypes.OpenText));
        Assert.That(normalized.QuestionCount, Is.EqualTo(5));
        Assert.That(normalized.AssignPoints, Is.False);
    }

    [Test]
    public void Normalized_FormerMixedDifficulty_FallsBackToOnLevel()
    {
        var normalized = new GenerationPreferences(
            "/lessons/year7",
            (QuizGenerationDifficulty)3).Normalized();

        Assert.That(normalized.Difficulty, Is.EqualTo(QuizGenerationDifficulty.OnLevel));
        Assert.That(QuizGenerationService.DefaultDifficulty, Is.EqualTo(QuizGenerationDifficulty.OnLevel));
    }
}
