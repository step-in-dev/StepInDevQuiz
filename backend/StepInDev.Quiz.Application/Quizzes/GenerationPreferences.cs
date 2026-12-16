using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record GenerationPreferences(
    QuizGenerationDifficulty Difficulty = QuizGenerationService.DefaultDifficulty,
    QuizGenerationQuestionTypes QuestionTypes = QuizGenerationService.DefaultQuestionTypes,
    int QuestionCount = QuizGenerationService.DefaultQuestionCount,
    bool AssignPoints = true,
    int CrosswordWordCount = CrosswordLlmService.DefaultWordCount,
    string QuizPrompt = "",
    string CrosswordWordsPrompt = "",
    string CrosswordCluesPrompt = "")
{
    /// <summary>Materials for quiz generation and variants. Defaults to the StepInDev pack.</summary>
    public IReadOnlyList<MaterialSelection> QuizMaterials { get; init; } =
        BuiltInMaterialCatalog.DefaultSelections;

    /// <summary>Materials for crossword generation. Defaults to the StepInDev pack.</summary>
    public IReadOnlyList<MaterialSelection> CrosswordMaterials { get; init; } =
        BuiltInMaterialCatalog.DefaultSelections;

    /// <summary>Default batch size when adding LLM-generated questions to an existing quiz.</summary>
    public int AdditionalQuestionCount { get; init; } =
        QuizGenerationService.DefaultAdditionalQuestionCount;

    public static GenerationPreferences Empty { get; } = new();

    public GenerationPreferences Normalized()
    {
        return new GenerationPreferences(
            NormalizeDifficulty(Difficulty),
            QuestionTypes & QuizGenerationQuestionTypes.All,
            QuizGenerationService.ClampQuestionCount(QuestionCount),
            AssignPoints,
            CrosswordLlmService.ClampWordCount(CrosswordWordCount),
            QuizPrompt?.Trim() ?? string.Empty,
            CrosswordWordsPrompt?.Trim() ?? string.Empty,
            CrosswordCluesPrompt?.Trim() ?? string.Empty)
        {
            QuizMaterials = MaterialSelection.NormalizeList(QuizMaterials),
            CrosswordMaterials = MaterialSelection.NormalizeList(CrosswordMaterials),
            AdditionalQuestionCount = QuizGenerationService.ClampAdditionalQuestionCount(
                AdditionalQuestionCount,
                QuizGenerationService.MaxQuestionCount)
        };
    }

    public bool Equals(GenerationPreferences? other) =>
        other is not null
        && Difficulty == other.Difficulty
        && QuestionTypes == other.QuestionTypes
        && QuestionCount == other.QuestionCount
        && AssignPoints == other.AssignPoints
        && CrosswordWordCount == other.CrosswordWordCount
        && QuizPrompt == other.QuizPrompt
        && CrosswordWordsPrompt == other.CrosswordWordsPrompt
        && CrosswordCluesPrompt == other.CrosswordCluesPrompt
        && AdditionalQuestionCount == other.AdditionalQuestionCount
        && MaterialsEqual(QuizMaterials, other.QuizMaterials)
        && MaterialsEqual(CrosswordMaterials, other.CrosswordMaterials);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Difficulty);
        hash.Add(QuestionTypes);
        hash.Add(QuestionCount);
        hash.Add(AssignPoints);
        hash.Add(CrosswordWordCount);
        hash.Add(QuizPrompt);
        hash.Add(CrosswordWordsPrompt);
        hash.Add(CrosswordCluesPrompt);
        hash.Add(AdditionalQuestionCount);
        AddMaterialsHash(ref hash, QuizMaterials);
        AddMaterialsHash(ref hash, CrosswordMaterials);
        return hash.ToHashCode();
    }

    private static bool MaterialsEqual(
        IReadOnlyList<MaterialSelection>? left,
        IReadOnlyList<MaterialSelection>? right)
    {
        var leftList = left ?? [];
        var rightList = right ?? [];
        return leftList.Count == rightList.Count && leftList.SequenceEqual(rightList);
    }

    private static void AddMaterialsHash(ref HashCode hash, IReadOnlyList<MaterialSelection>? materials)
    {
        if (materials is null)
        {
            hash.Add(0);
            return;
        }

        hash.Add(materials.Count);
        foreach (var material in materials)
        {
            hash.Add(material);
        }
    }

    private static QuizGenerationDifficulty NormalizeDifficulty(QuizGenerationDifficulty difficulty) =>
        Enum.IsDefined(difficulty)
            ? difficulty
            : QuizGenerationService.DefaultDifficulty;
}
