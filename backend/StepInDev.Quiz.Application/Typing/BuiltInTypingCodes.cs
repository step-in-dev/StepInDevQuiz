namespace StepInDev.Quiz.Application.Typing;

public static class BuiltInTypingCodes
{
    private static readonly BuiltInTypingTexts Catalog = new();

    public static bool IsTaken(string code) => Catalog.IsCodeTaken(code);
}
