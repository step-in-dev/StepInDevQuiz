namespace StepInDev.Quiz.Application.Crosswords;

public interface IBuiltInCrosswords
{
    IReadOnlyList<BuiltInCrossword> All { get; }

    bool TryGetById(string id, out BuiltInCrossword crossword);

    bool TryGetByCode(string code, out BuiltInCrossword crossword);

    bool IsCodeTaken(string code);
}
