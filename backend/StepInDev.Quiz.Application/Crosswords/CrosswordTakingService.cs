using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordTakingService : ICrosswordTakingService
{
    private readonly ICrosswordRepository _repository;
    private readonly IBuiltInCrosswords _builtIn;

    public CrosswordTakingService(
        ICrosswordRepository repository,
        IBuiltInCrosswords builtIn)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(builtIn);
        _repository = repository;
        _builtIn = builtIn;
    }

    public async Task<StudentCrosswordDocument> GetStudentDocument(
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalize(code)
            ?? throw CrosswordNotFoundException.ForCode(code);

        if (normalized.Length == JoinCode.BuiltInLength)
        {
            if (!_builtIn.TryGetByCode(normalized, out var builtIn))
            {
                throw CrosswordNotFoundException.ForCode(normalized);
            }

            return ToDocument(builtIn.Id, builtIn.Title, builtIn.Layout);
        }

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
