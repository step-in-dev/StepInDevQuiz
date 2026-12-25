using StepInDev.Quiz.Application;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class JoinCodeRecord
{
    public string EntityType { get; set; } = string.Empty;

    public string EntityId { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;
}

internal static class JoinCodeEntityTypes
{
    public const string Quiz = "Quiz";
    public const string Crossword = "Crossword";
    public const string TypingText = "TypingText";
    public const string TypingCatalog = "TypingCatalog";

    public static JoinCodeTarget ToTarget(string entityType) => entityType switch
    {
        Quiz => JoinCodeTarget.Quiz,
        Crossword => JoinCodeTarget.Crossword,
        TypingText => JoinCodeTarget.TypingText,
        TypingCatalog => JoinCodeTarget.TypingCatalog,
        _ => JoinCodeTarget.None
    };
}
