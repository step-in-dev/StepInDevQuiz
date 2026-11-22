namespace StepInDev.Quiz.Application.Crosswords;

public sealed record StudentCrosswordDocument(
    string Id,
    string Title,
    int Rows,
    int Columns,
    IReadOnlyList<StudentCrosswordPlacement> Across,
    IReadOnlyList<StudentCrosswordPlacement> Down);

public sealed record StudentCrosswordPlacement(
    int Number,
    int Row,
    int Column,
    string Answer,
    string Clue);
