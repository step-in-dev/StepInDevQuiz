namespace StepInDev.Quiz.Application.Quizzes;

public sealed record GenerationPreferences(string MaterialsFolderPath)
{
    public static GenerationPreferences Empty { get; } = new(string.Empty);

    public GenerationPreferences Normalized()
    {
        return new GenerationPreferences(MaterialsFolderPath?.Trim() ?? string.Empty);
    }
}
