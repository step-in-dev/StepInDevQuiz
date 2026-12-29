using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordTakingService : ICrosswordTakingService
{
    private readonly ICrosswordRepository _repository;

    public CrosswordTakingService(ICrosswordRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
    }

    public async Task<StudentCrosswordDocument> GetStudentDocument(
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalizeUserCode(code)
            ?? throw CrosswordNotFoundException.ForCode(code);

        var crossword = await _repository.GetByCode(normalized, cancellationToken)
            ?? throw CrosswordNotFoundException.ForCode(normalized);

        return ToDocument(crossword.Id.ToString(), crossword.Title, crossword.Layout);
    }

    private static StudentCrosswordDocument ToDocument(
        string id,
        string title,
        CrosswordLayout layout) =>
        new(
            id,
            CrosswordText.DisplayTitle(title),
            layout.Rows,
            layout.Columns,
            layout.Across.Select(ToPlacement).ToList(),
            layout.Down.Select(ToPlacement).ToList());

    private static StudentCrosswordPlacement ToPlacement(CrosswordPlacement placement) =>
        new(placement.Number, placement.Row, placement.Column, placement.Answer, placement.Clue);
}
