namespace StepInDev.Quiz.Domain.Crosswords;

public static class CrosswordLimits
{
    public const int MaxWords = 30;
    public const int MinWordLength = 2;
    public const int MaxWordLength = 15;
    public const int MaxClueLength = 200;
    public const int MaxGridSize = 20;
    public const int GenerationAttempts = 100;
    public const int MaxPackageBytes = 2 * 1024 * 1024;
}
