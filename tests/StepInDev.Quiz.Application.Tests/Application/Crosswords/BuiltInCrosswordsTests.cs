using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class BuiltInCrosswordsTests
{
    [Test]
    public void All_LoadsTwentyFourCrosswordsForGradesSixToEightWithUniqueCodes()
    {
        var catalog = new BuiltInCrosswords();
        var typing = new BuiltInTypingTexts();
        var all = catalog.All;

        Assert.That(all, Has.Count.EqualTo(24));
        Assert.That(all.Select(item => item.Id).Distinct().Count(), Is.EqualTo(24));
        Assert.That(all.Select(item => item.Code).Distinct().Count(), Is.EqualTo(24));
        Assert.That(all.Count(item => item.Grade == 6), Is.EqualTo(8));
        Assert.That(all.Count(item => item.Grade == 7), Is.EqualTo(8));
        Assert.That(all.Count(item => item.Grade == 8), Is.EqualTo(8));

        foreach (var crossword in all)
        {
            Assert.That(JoinCode.IsBuiltInCode(crossword.Code), Is.True, crossword.Id);
            Assert.That(JoinCode.IsUserCode(crossword.Code), Is.False, crossword.Id);
            Assert.That(typing.IsCodeTaken(crossword.Code), Is.False, crossword.Id);
            Assert.That(crossword.Title, Is.Not.Empty, crossword.Id);
            Assert.That(crossword.Source, Is.Not.Empty, crossword.Id);
            Assert.That(crossword.Layout.PlacedCount, Is.GreaterThanOrEqualTo(12), crossword.Id);
            Assert.That(crossword.Layout.Rows, Is.InRange(1, CrosswordLimits.MaxGridSize), crossword.Id);
            Assert.That(crossword.Layout.Columns, Is.InRange(1, CrosswordLimits.MaxGridSize), crossword.Id);
            Assert.That(crossword.Layout.Across, Is.Not.Empty, crossword.Id);
            Assert.That(crossword.Layout.Down, Is.Not.Empty, crossword.Id);

            foreach (var placement in crossword.Layout.Placements)
            {
                Assert.That(placement.Answer.Length, Is.InRange(3, CrosswordLimits.MaxWordLength), crossword.Id);
                Assert.That(placement.Answer.All(IsCyrillicOrHyphen), Is.True, $"{crossword.Id}/{placement.Answer}");
                Assert.That(placement.Clue.Length, Is.InRange(1, CrosswordLimits.MaxClueLength), crossword.Id);
                Assert.That(placement.Clue, Does.Not.Contain('\n').And.Not.Contain('\r'), crossword.Id);
            }

            Assert.That(IsGridConnected(crossword.Layout), Is.True, crossword.Id);

            Assert.That(catalog.TryGetById(crossword.Id, out var byId), Is.True);
            Assert.That(byId.Code, Is.EqualTo(crossword.Code));
            Assert.That(catalog.TryGetByCode(crossword.Code, out var byCode), Is.True);
            Assert.That(byCode.Id, Is.EqualTo(crossword.Id));
            Assert.That(catalog.TryGetByCode($"  {crossword.Code.ToLowerInvariant()}  ", out var normalized), Is.True);
            Assert.That(normalized.Id, Is.EqualTo(crossword.Id));
            Assert.That(catalog.IsCodeTaken(crossword.Code), Is.True);
        }
    }

    [Test]
    public async Task DuplicateBuiltIn_CreatesCustomCopyWithUserCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeCrosswordRepository();
        var builtIn = new BuiltInCrosswords();
        var service = new CrosswordService(repository, time, joinCodes: null, builtIn);
        var source = builtIn.All[0];

        var createdId = await service.DuplicateBuiltIn(source.Id, folderId: null);
        var details = await service.GetById(createdId);

        Assert.That(details.Title, Is.EqualTo(source.Title));
        Assert.That(JoinCode.IsUserCode(details.Code), Is.True);
        Assert.That(details.Code, Is.Not.EqualTo(source.Code));
        Assert.That(details.Layout.PlacedCount, Is.EqualTo(source.Layout.PlacedCount));
        Assert.That(details.Layout.Rows, Is.EqualTo(source.Layout.Rows));
        Assert.That(details.Layout.Columns, Is.EqualTo(source.Layout.Columns));
    }

    [Test]
    public void DuplicateBuiltIn_UnknownId_ThrowsNotFound()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new CrosswordService(new FakeCrosswordRepository(), time, joinCodes: null, new BuiltInCrosswords());

        var ex = Assert.ThrowsAsync<CrosswordNotFoundException>(() =>
            service.DuplicateBuiltIn("missing-id", folderId: null));

        Assert.That(ex!.Message, Does.Contain("missing-id"));
    }

    [Test]
    public async Task CrosswordTakingService_ResolvesBuiltInCode()
    {
        var builtIn = new BuiltInCrosswords();
        var source = builtIn.All[0];
        var taking = new CrosswordTakingService(new FakeCrosswordRepository(), builtIn);

        var document = await taking.GetStudentDocument(source.Code.ToLowerInvariant());

        Assert.That(document.Id, Is.EqualTo(source.Id));
        Assert.That(document.Title, Is.EqualTo(source.Title));
        Assert.That(document.Rows, Is.EqualTo(source.Layout.Rows));
        Assert.That(document.Columns, Is.EqualTo(source.Layout.Columns));
        Assert.That(document.Across.Count + document.Down.Count, Is.EqualTo(source.Layout.PlacedCount));
    }

    [Test]
    public void CrosswordTakingService_UnknownBuiltInCode_ThrowsNotFound()
    {
        var taking = new CrosswordTakingService(new FakeCrosswordRepository(), new BuiltInCrosswords());

        var ex = Assert.ThrowsAsync<CrosswordNotFoundException>(() => taking.GetStudentDocument("ZZZZZ"));

        Assert.That(ex!.Message, Is.EqualTo("Кроссворд с кодом «ZZZZZ» не найден."));
    }

    private static bool IsCyrillicOrHyphen(char ch) =>
        (ch is >= 'А' and <= 'Я') || ch == '-';

    private static bool IsGridConnected(CrosswordLayout layout)
    {
        var occupied = new HashSet<(int Row, int Col)>();
        for (var r = 0; r < layout.Rows; r++)
        {
            for (var c = 0; c < layout.Columns; c++)
            {
                if (layout.GetCell(r, c) is not null)
                {
                    occupied.Add((r, c));
                }
            }
        }

        if (occupied.Count == 0)
        {
            return false;
        }

        var visited = new HashSet<(int Row, int Col)>();
        var queue = new Queue<(int Row, int Col)>();
        var first = occupied.First();
        visited.Add(first);
        queue.Enqueue(first);
        while (queue.Count > 0)
        {
            var (r, c) = queue.Dequeue();
            foreach (var next in new[] { (r - 1, c), (r + 1, c), (r, c - 1), (r, c + 1) })
            {
                if (occupied.Contains(next) && visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return visited.Count == occupied.Count;
    }
}
