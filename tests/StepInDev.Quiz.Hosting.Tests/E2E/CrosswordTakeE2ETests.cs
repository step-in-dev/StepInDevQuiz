using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[TestFixture]
public sealed class CrosswordTakeE2ETests
{
    private PlaywrightBrowserSession _browser = null!;
    private KestrelStudentHostFactory _factory = null!;
    private IBrowserContext _context = null!;
    private IPage _page = null!;
    private PlaywrightPageDiagnostics? _diagnostics;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new KestrelStudentHostFactory();
        _browser = await PlaywrightBrowserSession.LaunchAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _factory?.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        _context = await _browser.Browser.NewContextAsync();
        _page = await _context.NewPageAsync();
        _diagnostics = PlaywrightPageDiagnostics.Attach(_page);
    }

    [TearDown]
    public async Task TearDown()
    {
        _diagnostics?.WriteIfTestFailed();
        _diagnostics?.Dispose();
        _diagnostics = null;

        if (_context is not null)
        {
            await _context.DisposeAsync();
        }
    }

    [Test]
    public async Task TypeCheckAndReload_RestoresLettersAndCompletesCrossword()
    {
        var seeded = await SeedCatCrossword();
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var crossword = _page.Locator("stepindev-crossword");
        await Assertions.Expect(crossword.Locator("h1")).ToHaveTextAsync(seeded.Title);
        await Assertions.Expect(crossword.Locator(".board")).ToBeVisibleAsync();

        await TypeLetters(crossword, "КИТ");
        await crossword.Locator("[data-action='check']").ClickAsync();
        await Assertions.Expect(Cell(crossword, 0, 0)).ToHaveClassAsync(new Regex(@"\bcorrect\b"));
        await Assertions.Expect(Cell(crossword, 0, 2)).ToHaveClassAsync(new Regex(@"\bcorrect\b"));
        await Assertions.Expect(Cell(crossword, 0, 1)).ToHaveClassAsync(new Regex(@"\bwrong\b"));

        await _page.ReloadAsync();
        await Assertions.Expect(Cell(crossword, 0, 0).Locator(".cell-letter")).ToHaveTextAsync("К");
        await Assertions.Expect(Cell(crossword, 0, 1).Locator(".cell-letter")).ToHaveTextAsync("И");
        await Assertions.Expect(Cell(crossword, 0, 2).Locator(".cell-letter")).ToHaveTextAsync("Т");

        await Cell(crossword, 0, 1).ClickAsync();
        await TypeLetters(crossword, "О");
        await Assertions.Expect(Cell(crossword, 0, 1).Locator(".cell-letter")).ToHaveTextAsync("О");

        await crossword.Locator("[data-clue='down:2']").ClickAsync();
        await Assertions.Expect(crossword.Locator(".clue-banner-meta")).ToContainTextAsync("по вертикали");
        await TypeLetters(crossword, "ОК");
        await Assertions.Expect(Cell(crossword, 0, 2).Locator(".cell-letter")).ToHaveTextAsync("Т");
        await Assertions.Expect(Cell(crossword, 1, 2).Locator(".cell-letter")).ToHaveTextAsync("О");
        await Assertions.Expect(Cell(crossword, 2, 2).Locator(".cell-letter")).ToHaveTextAsync("К");
        await Assertions.Expect(crossword.Locator(".status")).ToBeVisibleAsync();
        await Assertions.Expect(crossword.Locator(".status")).ToHaveTextAsync("Кроссворд разгадан!");
    }

    [Test]
    public async Task HintLetter_OnSelectedWord_UsesReadableInk()
    {
        var seeded = await SeedCatCrossword();
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var crossword = _page.Locator("stepindev-crossword");
        await Assertions.Expect(crossword.Locator(".board")).ToBeVisibleAsync();
        await crossword.Locator("[data-action='hint']").ClickAsync();

        var hinted = Cell(crossword, 0, 0);
        await Assertions.Expect(hinted).ToHaveClassAsync(new Regex(@"\bhinted\b"));
        await Assertions.Expect(hinted).ToHaveClassAsync(new Regex(@"\bactive-word\b"));
        await Assertions.Expect(hinted).Not.ToHaveClassAsync(new Regex(@"\bcursor\b"));

        var color = await hinted.Locator(".cell-letter").EvaluateAsync<string>(
            "el => getComputedStyle(el).color");
        Assert.That(color, Is.EqualTo("rgb(255, 255, 255)"));
        Assert.That(color, Is.Not.EqualTo("rgb(31, 90, 153)"));
    }

    [Test]
    public async Task HintShortcut_RevealsLetterAndExposesTooltip()
    {
        var seeded = await SeedCatCrossword();
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var crossword = _page.Locator("stepindev-crossword");
        await Assertions.Expect(crossword.Locator(".board")).ToBeVisibleAsync();

        var hintButton = crossword.Locator("[data-action='hint']");
        await Assertions.Expect(hintButton).ToHaveAttributeAsync("title", "Подсказать букву (Alt+H)");
        await Assertions.Expect(hintButton).ToHaveAttributeAsync("aria-keyshortcuts", "Alt+H");

        await _page.Keyboard.PressAsync("Alt+KeyH");
        await Assertions.Expect(Cell(crossword, 0, 0).Locator(".cell-letter")).ToHaveTextAsync("К");

        await crossword.Locator("[data-action='check']").FocusAsync();
        await _page.Keyboard.PressAsync("Alt+KeyH");
        await Assertions.Expect(Cell(crossword, 0, 1).Locator(".cell-letter")).ToHaveTextAsync("О");

        await crossword.Locator(".clue-banner").ClickAsync();
        await _page.Keyboard.PressAsync("Alt+KeyH");
        await Assertions.Expect(Cell(crossword, 0, 2).Locator(".cell-letter")).ToHaveTextAsync("Т");
    }

    [Test]
    public async Task TwentyColumnGrid_DoesNotOverflowOrOverlapClues()
    {
        var seeded = await SeedWideCrossword();
        foreach (var (width, height) in new[] { (1366, 768), (850, 768), (390, 844) })
        {
            await _page.SetViewportSizeAsync(width, height);
            await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

            var crossword = _page.Locator("stepindev-crossword");
            await Assertions.Expect(crossword.Locator(".board")).ToBeVisibleAsync();
            var toggle = crossword.Locator(".clues-toggle");
            var clues = crossword.Locator(".clue-lists");
            if (width <= 832)
            {
                await Assertions.Expect(toggle).ToBeVisibleAsync();
                await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-expanded", "false");
                await Assertions.Expect(clues).ToBeHiddenAsync();
                await AssertActionsBetweenBoardAndClues(crossword);
                await AssertDirectionToggleDoesNotScroll(crossword);

                await toggle.ClickAsync();
                await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-expanded", "true");
                await AssertActionsBetweenBoardAndClues(crossword);
                await AssertDirectionToggleDoesNotScroll(crossword);
            }
            else
            {
                await Assertions.Expect(toggle).ToBeHiddenAsync();
            }

            await Assertions.Expect(clues).ToBeVisibleAsync();

            var fits = await crossword.EvaluateAsync<bool>(
                @"el => {
                    const board = el.shadowRoot?.querySelector('.board')?.getBoundingClientRect();
                    const clues = el.shadowRoot?.querySelector('.clue-lists')?.getBoundingClientRect();
                    if (!board || !clues) return false;
                    const overflow = document.documentElement.scrollWidth
                        > document.documentElement.clientWidth + 1;
                    const overlap = !(
                        board.right <= clues.left + 1
                        || clues.right <= board.left + 1
                        || board.bottom <= clues.top + 1
                        || clues.bottom <= board.top + 1);
                    return !overflow && !overlap;
                }");
            Assert.That(fits, Is.True, $"viewport {width}x{height}");
        }
    }

    [Test]
    public async Task StickyBanner_StaysAboveActiveCellWhenScrolled()
    {
        var seeded = await SeedWideCrossword();
        await _page.SetViewportSizeAsync(640, 500);
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var crossword = _page.Locator("stepindev-crossword");
        await Assertions.Expect(crossword.Locator(".board")).ToBeVisibleAsync();

        // Toggle direction on cell (0,0) so it is the active cursor at the top of the vertical word.
        await crossword.Locator(".letter-input").ClickAsync();
        await Assertions.Expect(crossword.Locator(".clue-banner-meta")).ToContainTextAsync("по вертикали");

        // Scroll until the top edge of the active cell sits underneath the sticky banner.
        await crossword.EvaluateAsync(
            @"el => {
                const cell = el.shadowRoot.querySelector('.cell.cursor');
                const target = cell.getBoundingClientRect().top + window.scrollY;
                window.scrollTo(0, target);
            }");
        await _page.EvaluateAsync(
            "() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");

        var hitBanner = await crossword.EvaluateAsync<bool>(
            @"el => {
                const banner = el.shadowRoot.querySelector('.clue-banner');
                const cell = el.shadowRoot.querySelector('.cell.cursor');
                const bannerRect = banner.getBoundingClientRect();
                const cellRect = cell.getBoundingClientRect();
                const left = Math.max(bannerRect.left, cellRect.left);
                const right = Math.min(bannerRect.right, cellRect.right);
                const top = Math.max(bannerRect.top, cellRect.top);
                const bottom = Math.min(bannerRect.bottom, cellRect.bottom);
                if (right <= left || bottom <= top) return false;
                const hit = el.shadowRoot.elementFromPoint((left + right) / 2, (top + bottom) / 2);
                return banner.contains(hit);
            }");
        Assert.That(hitBanner, Is.True, "Sticky clue banner must paint and receive hits above the active cell.");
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

    private async Task<CrosswordDetails> SeedWideCrossword()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICrosswordService>();
        var layout = CrosswordLayout.FromPlacements(
            20,
            20,
            [
                new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                new CrosswordPlacement(1, 0, 0, CrosswordDirection.Down, "КИТ", "млекопитающее")
            ]);
        var id = await service.Create("Широкая сетка", folderId: null, layout);
        return await service.GetById(id);
    }

    private static ILocator Cell(ILocator crossword, int row, int column) =>
        crossword.Locator($".cell[data-row='{row}'][data-column='{column}']");

    private static async Task AssertActionsBetweenBoardAndClues(ILocator crossword)
    {
        var ordered = await crossword.EvaluateAsync<bool>(
            @"el => {
                const board = el.shadowRoot?.querySelector('.board')?.getBoundingClientRect();
                const actions = el.shadowRoot?.querySelector('.actions')?.getBoundingClientRect();
                const panel = el.shadowRoot?.querySelector('.clues-panel')?.getBoundingClientRect();
                if (!board || !actions || !panel) return false;
                return board.bottom <= actions.top + 1 && actions.bottom <= panel.top + 1;
            }");
        Assert.That(ordered, Is.True, "Expected actions between board and clues panel");
    }

    private async Task AssertDirectionToggleDoesNotScroll(ILocator crossword)
    {
        var input = crossword.Locator(".letter-input");
        await input.FocusAsync();
        await input.ScrollIntoViewIfNeededAsync();
        var beforeMeta = await crossword.Locator(".clue-banner-meta").TextContentAsync();
        var beforeScroll = await _page.EvaluateAsync<double>("() => window.scrollY");
        await input.ClickAsync();
        await Assertions.Expect(crossword.Locator(".clue-banner-meta")).Not.ToHaveTextAsync(beforeMeta!);
        var afterScroll = await _page.EvaluateAsync<double>("() => window.scrollY");
        Assert.That(afterScroll, Is.EqualTo(beforeScroll), "Toggling direction must not scroll page");
    }

    private async Task TypeLetters(ILocator crossword, string letters)
    {
        await crossword.Locator(".letter-input").FocusAsync();
        foreach (var letter in letters)
        {
            await _page.Keyboard.InsertTextAsync(letter.ToString());
        }
    }
}
