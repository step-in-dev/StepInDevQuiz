using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[TestFixture]
[NonParallelizable]
public sealed class CrosswordTakeE2ETests
{
    private KestrelStudentHostFactory _factory = null!;
    private IBrowserContext _context = null!;
    private IPage _page = null!;

    [SetUp]
    public async Task SetUp()
    {
        _factory = new KestrelStudentHostFactory();
        _context = await PlaywrightBrowserFixture.Browser.NewContextAsync();
        _page = await _context.NewPageAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_context is not null)
        {
            await _context.DisposeAsync();
        }

        _factory?.Dispose();
    }

    [Test]
    public async Task TypeCheckAndReload_RestoresLettersAndCompletesCrossword()
    {
        var seeded = await SeedCatCrossword();
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var crossword = _page.Locator("stepindev-crossword");
        await Assertions.Expect(crossword.Locator("h1")).ToHaveTextAsync(seeded.Title);
        await Assertions.Expect(crossword.Locator(".board")).ToBeVisibleAsync();

        await ClickCell(crossword, 0, 0);
        await TypeLetters(crossword, "КИТ");
        await crossword.Locator("[data-action='check']").ClickAsync();
        await Assertions.Expect(Cell(crossword, 0, 0)).ToHaveClassAsync(new Regex(@"\bcorrect\b"));
        await Assertions.Expect(Cell(crossword, 0, 2)).ToHaveClassAsync(new Regex(@"\bcorrect\b"));
        await Assertions.Expect(Cell(crossword, 0, 1)).ToHaveClassAsync(new Regex(@"\bwrong\b"));

        await _page.ReloadAsync();
        await Assertions.Expect(Cell(crossword, 0, 0).Locator(".cell-letter")).ToHaveTextAsync("К");
        await Assertions.Expect(Cell(crossword, 0, 1).Locator(".cell-letter")).ToHaveTextAsync("И");
        await Assertions.Expect(Cell(crossword, 0, 2).Locator(".cell-letter")).ToHaveTextAsync("Т");

        await ClickCell(crossword, 0, 1);
        await TypeLetters(crossword, "О");
        await Assertions.Expect(Cell(crossword, 0, 1).Locator(".cell-letter")).ToHaveTextAsync("О");

        await crossword.Locator("[data-clue='down:2']").ClickAsync();
        await Assertions.Expect(crossword.Locator(".clue-banner-meta")).ToContainTextAsync("по вертикали");
        await ClickCell(crossword, 0, 2);
        await TypeLetters(crossword, "ТОК");
        await Assertions.Expect(Cell(crossword, 0, 2).Locator(".cell-letter")).ToHaveTextAsync("Т");
        await Assertions.Expect(Cell(crossword, 1, 2).Locator(".cell-letter")).ToHaveTextAsync("О");
        await Assertions.Expect(Cell(crossword, 2, 2).Locator(".cell-letter")).ToHaveTextAsync("К");
        await Assertions.Expect(crossword.Locator(".status")).ToBeVisibleAsync();
        await Assertions.Expect(crossword.Locator(".status")).ToHaveTextAsync("Кроссворд разгадан!");
    }

    private async Task<CrosswordDetails> SeedCatCrossword()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICrosswordService>();
        var layout = CrosswordLayout.FromPlacements(
            3,
            3,
            [
                new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                new CrosswordPlacement(2, 0, 2, CrosswordDirection.Down, "ТОК", "электричество")
            ]);
        var id = await service.Create("Информатика", folderId: null, layout);
        return await service.GetById(id);
    }

    private static ILocator Cell(ILocator crossword, int row, int column) =>
        crossword.Locator($".cell[data-row='{row}'][data-column='{column}']");

    private static Task ClickCell(ILocator crossword, int row, int column) =>
        Cell(crossword, row, column).DispatchEventAsync("click");

    private static async Task TypeLetters(ILocator crossword, string letters)
    {
        var input = crossword.Locator(".letter-input");
        await input.FocusAsync();
        foreach (var letter in letters)
        {
            await input.EvaluateAsync(
                """
                (el, ch) => {
                  el.dispatchEvent(new InputEvent('beforeinput', {
                    inputType: 'insertText',
                    data: ch,
                    bubbles: true,
                    cancelable: true
                  }));
                }
                """,
                letter.ToString());
        }
    }
}
