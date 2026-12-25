using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordTakingService : ICrosswordTakingService
{
    private readonly ICrosswordRepository _repository;

    public CrosswordTakingService(ICrosswordRepository repository)
    {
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

        return new StudentCrosswordDocument(
            crossword.Id.ToString(),
            CrosswordText.DisplayTitle(crossword.Title),
            crossword.Layout.Rows,
            crossword.Layout.Columns,
            crossword.Layout.Across.Select(ToPlacement).ToList(),
            crossword.Layout.Down.Select(ToPlacement).ToList());
    }

    private static StudentCrosswordPlacement ToPlacement(CrosswordPlacement placement) =>
        new(placement.Number, placement.Row, placement.Column, placement.Answer, placement.Clue);
}
