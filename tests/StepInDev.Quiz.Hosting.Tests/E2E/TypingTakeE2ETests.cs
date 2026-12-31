using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[TestFixture]
public sealed class TypingTakeE2ETests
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
    public async Task CustomText_BlocksMistakesCompletesAndTogglesKeyboard()
    {
        var seeded = await SeedReadyText("кот сидит.");
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var typing = _page.Locator("stepindev-typing");
        await Assertions.Expect(typing.Locator("h1")).ToHaveTextAsync(seeded.Title);
        await Assertions.Expect(typing.Locator(".keyboard")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".key.is-target")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".typing-caret")).ToBeVisibleAsync();

        await typing.EvaluateAsync(
            @"el => {
                el.shadowRoot?.querySelector('.typing-input')?.blur();
            }");
        await TypeKey(_page, "x");
        await Assertions.Expect(typing.Locator(".layout-banner")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".layout-banner")).ToContainTextAsync("переключите на RU");
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Ошибки: 0");
        await Assertions.Expect(typing.Locator(".ch.is-current")).ToHaveTextAsync("к");
        Assert.That(
            await typing.EvaluateAsync<bool>(
                "el => el.shadowRoot?.activeElement?.classList.contains('typing-input') === true"),
            Is.True);

        await TypeKey(_page, "а");
        await Assertions.Expect(typing.Locator(".layout-banner")).ToBeHiddenAsync();
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Ошибки: 1");
        await Assertions.Expect(typing.Locator(".ch.is-current")).ToHaveTextAsync("к");
        Assert.That(
            await typing.EvaluateAsync<bool>(
                "el => el.shadowRoot?.activeElement?.classList.contains('typing-input') === true"),
            Is.True);

        await typing.Locator("h1").ClickAsync();
        Assert.That(
            await typing.EvaluateAsync<bool>(
                "el => el.shadowRoot?.activeElement?.classList.contains('typing-input') === true"),
            Is.True);

        await typing.Locator(".keyboard-toggle").ClickAsync();
        await Assertions.Expect(typing.Locator(".keyboard-wrap")).ToBeHiddenAsync();
        Assert.That(
            await typing.EvaluateAsync<bool>(
                "el => el.shadowRoot?.activeElement?.classList.contains('typing-input') === true"),
            Is.True);

        await typing.Locator(".keyboard-toggle").ClickAsync();
        await Assertions.Expect(typing.Locator(".keyboard")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".key.is-target")).ToBeVisibleAsync();

        await TypeBody(_page, "кот ");
        await _page.WaitForFunctionAsync(
            @"() => {
                const el = document.querySelector('stepindev-typing');
                const box = el?.shadowRoot?.querySelector('.typing-box');
                const current = el?.shadowRoot?.querySelector('.ch.is-current');
                if (!box || !current) return false;
                const boxRect = box.getBoundingClientRect();
                const curRect = current.getBoundingClientRect();
                const center = boxRect.left + boxRect.width / 2;
                const noScroll = box.scrollWidth <= box.clientWidth + 1;
                return noScroll && Math.abs(curRect.left - center) < 4;
            }");

        await TypeBody(_page, "сидит.");
        await Assertions.Expect(typing.Locator(".summary h2")).ToHaveTextAsync("Текст завершён");
        await Assertions.Expect(typing.Locator(".summary")).ToContainTextAsync("зн/мин");
        await Assertions.Expect(typing.Locator(".summary")).ToContainTextAsync("Точность");
    }

    [Test]
    public async Task CustomText_KeepsHudMetricAndProgressBarGeometryStableWhileTyping()
    {
        var seeded = await SeedReadyText("кот сидит дома.");
        await _page.Clock.InstallAsync();
        await _page.SetViewportSizeAsync(1280, 800);
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var typing = _page.Locator("stepindev-typing");
        await Assertions.Expect(typing.Locator("h1")).ToHaveTextAsync(seeded.Title);
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Скорость: 0 зн/мин");
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Точность: 100%");
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Ошибки: 0");

        var baseline = await CaptureHudGeometry(typing);
        Assert.That(baseline.Progress.Left, Is.GreaterThan(baseline.Errors.Left));

        await TypeKey(_page, "к");
        await TypeKey(_page, "а");
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Точность: 50%");
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Ошибки: 1");
        await AssertHudGeometryStable(typing, baseline);

        await TypeKey(_page, "о");
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Точность: 66.7%");
        await AssertHudGeometryStable(typing, baseline);

        await TypeBody(_page, new string('а', 9));
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Ошибки: 10");
        await Assertions.Expect(typing.Locator(".hud")).ToContainTextAsync("Точность: 16.7%");
        await AssertHudGeometryStable(typing, baseline);

        await _page.Clock.FastForwardAsync(1000);
        await TypeKey(_page, "т");
        await Assertions.Expect(typing.Locator(".hud-stat").First)
            .ToHaveTextAsync(new Regex(@"^Скорость: [1-9]\d* зн/мин$"));
        await AssertHudGeometryStable(typing, baseline);

        await _page.SetViewportSizeAsync(500, 800);
        Assert.That(await HudHasNoHorizontalOverflow(typing), Is.True);
    }

    [Test]
    public async Task CustomText_ShowsHandsDiagramHighlightsOppositeThumbAndWrapsOnNarrowViewport()
    {
        var seeded = await SeedReadyText("кот сидит.");
        await _page.SetViewportSizeAsync(1280, 800);
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{seeded.Code}");

        var typing = _page.Locator("stepindev-typing");
        await Assertions.Expect(typing.Locator("h1")).ToHaveTextAsync(seeded.Title);
        await Assertions.Expect(typing.Locator(".keyboard")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".hand-left .hand-svg")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".hand-right .hand-svg")).ToBeVisibleAsync();

        var sideBySide = await typing.EvaluateAsync<bool>(
            @"el => {
                const hud = el.shadowRoot?.querySelector('.hud')?.getBoundingClientRect();
                const box = el.shadowRoot?.querySelector('.typing-box')?.getBoundingClientRect();
                const kb = el.shadowRoot?.querySelector('.keyboard-wrap')?.getBoundingClientRect();
                const left = el.shadowRoot?.querySelector('.hand-left')?.getBoundingClientRect();
                const right = el.shadowRoot?.querySelector('.hand-right')?.getBoundingClientRect();
                if (!hud || !box || !kb || !left || !right) return false;
                const aligned = Math.abs(hud.width - box.width) < 2 && Math.abs(box.width - kb.width) < 2;
                const beside = left.right <= kb.left + 1 && right.left >= kb.right - 1
                    && left.bottom > kb.top && right.bottom > kb.top;
                return aligned && beside;
            }");
        Assert.That(sideBySide, Is.True);

        // Typing "кот" ends on 'т' (KeyN, right index), so Space must highlight the left thumb.
        await TypeBody(_page, "кот");
        await Assertions.Expect(typing.Locator(".hand-left .hand-dot[data-finger='lt'].is-active"))
            .ToHaveCountAsync(1);
        await Assertions.Expect(typing.Locator(".hand-right .hand-dot.is-active"))
            .ToHaveCountAsync(0);

        // Toggle hands off independently of the keyboard and verify input stays focused.
        await typing.Locator(".hands-toggle").ClickAsync();
        await Assertions.Expect(typing.Locator(".hand-left")).ToBeHiddenAsync();
        await Assertions.Expect(typing.Locator(".hand-right")).ToBeHiddenAsync();
        await Assertions.Expect(typing.Locator(".keyboard")).ToBeVisibleAsync();
        Assert.That(
            await typing.EvaluateAsync<bool>(
                "el => el.shadowRoot?.activeElement?.classList.contains('typing-input') === true"),
            Is.True);

        await typing.Locator(".hands-toggle").ClickAsync();
        await Assertions.Expect(typing.Locator(".hand-left .hand-svg")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".hand-right .hand-svg")).ToBeVisibleAsync();

        // On narrow viewports, both palms wrap underneath the keyboard.
        await _page.SetViewportSizeAsync(800, 900);
        var wrappedBelow = await typing.EvaluateAsync<bool>(
            @"el => {
                const kb = el.shadowRoot?.querySelector('.keyboard-wrap')?.getBoundingClientRect();
                const left = el.shadowRoot?.querySelector('.hand-left')?.getBoundingClientRect();
                const right = el.shadowRoot?.querySelector('.hand-right')?.getBoundingClientRect();
                if (!kb || !left || !right) return false;
                return left.top >= kb.bottom - 1 && right.top >= kb.bottom - 1;
            }");
        Assert.That(wrappedBelow, Is.True);
    }

    [Test]
    public async Task Catalog_FiltersBelarusianTextAndReturnsToList()
    {
        var catalog = await GetCatalogSettings();
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{catalog.Code}");

        var root = _page.Locator("stepindev-typing-catalog");
        await Assertions.Expect(root.Locator("h1")).ToHaveTextAsync("Каталог текстов");
        await root.Locator("button[data-lang='be']").ClickAsync();
        await root.Locator(".catalog-row", new() { HasText = "Школьны перапынак" }).ClickAsync();

        var typing = root.Locator("stepindev-typing");
        await Assertions.Expect(typing.Locator("h1")).ToBeVisibleAsync();
        var body = await FetchCatalogText(catalog.Code, "be-warmup-01");
        await TypeBody(_page, body);
        await Assertions.Expect(typing.Locator(".summary h2")).ToHaveTextAsync("Текст завершён");
        await Assertions.Expect(typing.Locator(".summary button", new() { HasText = "Повторить" }))
            .ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".summary button", new() { HasText = "К списку текстов" }))
            .ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".summary button", new() { HasText = "Следующий текст" }))
            .ToHaveCountAsync(0);

        await typing.Locator("button.typing-back").ClickAsync();
        await Assertions.Expect(root.Locator("h1")).ToHaveTextAsync("Каталог текстов");
        var doneRow = root.Locator(".catalog-row.is-done", new() { HasText = "Школьны перапынак" });
        await Assertions.Expect(doneRow).ToBeVisibleAsync();
        await Assertions.Expect(doneRow.Locator(".catalog-row-status.is-done")).ToHaveTextAsync("✓");
    }

    [Test]
    public async Task Catalog_IsolatesTabsAndResetsSessionInPlace()
    {
        var catalog = await GetCatalogSettings();
        var catalogUrl = $"{_factory.BaseAddress}/take/{catalog.Code}";
        await _page.GotoAsync(catalogUrl);

        var root = _page.Locator("stepindev-typing-catalog");
        await Assertions.Expect(root.Locator("h1")).ToHaveTextAsync("Каталог текстов");
        await Assertions.Expect(root.Locator(".catalog-reset")).ToHaveCountAsync(0);

        await CompleteCatalogRow(_page, root, catalog.Code, "ru-warmup-01", "Перемена в школе");
        await HideCatalogHintsAndReturn(root);
        await Assertions.Expect(root.Locator(".catalog-row.is-done", new() { HasText = "Перемена в школе" }))
            .ToBeVisibleAsync();
        await Assertions.Expect(root.Locator(".catalog-reset")).ToBeVisibleAsync();

        await root.Locator("button[data-lang='be']").ClickAsync();
        await Assertions.Expect(root.Locator("button[data-lang='be']"))
            .ToHaveAttributeAsync("aria-selected", "true");
        await _page.ReloadAsync();
        await Assertions.Expect(root.Locator("h1")).ToHaveTextAsync("Каталог текстов");
        await Assertions.Expect(root.Locator("button[data-lang='be']"))
            .ToHaveAttributeAsync("aria-selected", "true");
        await Assertions.Expect(root.Locator(".catalog-reset")).ToBeVisibleAsync();

        await AssertFreshCatalogTab(catalogUrl);

        await root.Locator(".catalog-reset").ClickAsync();
        await root.Locator(".catalog-reset-cancel").ClickAsync();
        await Assertions.Expect(root.Locator(".catalog-reset")).ToBeVisibleAsync();
        await Assertions.Expect(root.Locator("button[data-lang='be']"))
            .ToHaveAttributeAsync("aria-selected", "true");

        await root.Locator(".catalog-reset").ClickAsync();
        await root.Locator(".catalog-reset-ok").ClickAsync();
        await Assertions.Expect(root.Locator(".catalog-reset")).ToHaveCountAsync(0);
        await Assertions.Expect(root.Locator("button[data-lang='be']"))
            .ToHaveAttributeAsync("aria-selected", "true");

        await root.Locator("button[data-lang='ru']").ClickAsync();
        await Assertions.Expect(root.Locator(".catalog-row.is-done")).ToHaveCountAsync(0);
        await root.Locator(".catalog-row", new() { HasText = "Перемена в школе" }).ClickAsync();
        await AssertHintsVisible(root.Locator("stepindev-typing"));
    }

    [Test]
    public async Task ControlText_NameGateHidesHintsSubmitsAndLocksReload()
    {
        const string body = "кот сидит дома.";
        var text = await SeedControlText(body, allowHints: false);

        await _page.GotoAsync($"{_factory.BaseAddress}/take/{text.Code}");
        var session = _page.Locator("stepindev-typing-session");
        await Assertions.Expect(session.Locator("input[name='fullName']")).ToBeVisibleAsync();
        await session.Locator("input[name='fullName']").FillAsync("Иванов Иван");
        await session.Locator("button[type='submit']").ClickAsync();

        var typing = _page.Locator("stepindev-typing");
        await Assertions.Expect(typing.Locator(".typing-input")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".hud-toggles")).ToBeHiddenAsync();
        await Assertions.Expect(typing.Locator(".control-badge")).ToContainTextAsync("Иванов Иван");

        await TypeBody(_page, body);
        var summary = typing.Locator(".summary");
        await Assertions.Expect(summary.Locator("h2")).ToHaveTextAsync("Результат отправлен");
        await Assertions.Expect(summary).ToContainTextAsync("зн/мин");
        await Assertions.Expect(summary.GetByRole(AriaRole.Button, new() { Name = "Повторить" })).ToHaveCountAsync(0);

        await _page.ReloadAsync();
        await Assertions.Expect(session).ToContainTextAsync(
            "Вы уже отправили результат по этой попытке. Чтобы пройти ещё раз, откройте текст в новой вкладке.");
    }

    private async Task<TypingTextDetails> SeedControlText(string body, bool allowHints)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingTextService>();
        var id = await service.Create("Контроль", TypingLanguage.Ru, body, folderId: null);
        await service.Update(id, "Контроль", TypingLanguage.Ru, body, TypingMode.Control, allowHints);
        return await service.GetById(id);
    }

    private static async Task TypeBody(IPage page, string body) =>
        await page.EvaluateAsync(
            @"text => {
                for (const key of text) {
                    let target = document.activeElement;
                    while (target?.shadowRoot?.activeElement) {
                        target = target.shadowRoot.activeElement;
                    }
                    if (!target || target === document.body) {
                        target = document;
                    }
                    target.dispatchEvent(new KeyboardEvent('keydown', {
                        key,
                        bubbles: true,
                        cancelable: true,
                        composed: true
                    }));
                }
            }",
            body);

    private static Task TypeKey(IPage page, string key) => TypeBody(page, key);

    private async Task<TypingTextDetails> SeedReadyText(string body)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingTextService>();
        var id = await service.Create("Кот", TypingLanguage.Ru, body, folderId: null);
        return await service.GetById(id);
    }

    private async Task<TypingCatalogSettings> GetCatalogSettings()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITypingCatalogService>();
        return await service.GetSettings();
    }

    private async Task<string> FetchCatalogText(string catalogCode, string itemId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var taking = scope.ServiceProvider.GetRequiredService<ITypingTakingService>();
        var document = await taking.GetStudentCatalogText(catalogCode, itemId);
        return document.Body;
    }

    private async Task CompleteCatalogRow(
        IPage page,
        ILocator root,
        string catalogCode,
        string itemId,
        string title)
    {
        await root.Locator(".catalog-row", new() { HasText = title }).ClickAsync();
        var typing = root.Locator("stepindev-typing");
        await Assertions.Expect(typing.Locator("h1")).ToHaveTextAsync(title);
        await TypeBody(page, await FetchCatalogText(catalogCode, itemId));
        await Assertions.Expect(typing.Locator(".summary h2")).ToHaveTextAsync("Текст завершён");
        await typing.Locator("button.typing-back").ClickAsync();
        await Assertions.Expect(root.Locator("h1")).ToHaveTextAsync("Каталог текстов");
    }

    private static async Task HideCatalogHintsAndReturn(ILocator root)
    {
        await root.Locator(".catalog-row", new() { HasText = "Перемена в школе" }).ClickAsync();
        var typing = root.Locator("stepindev-typing");
        await Assertions.Expect(typing.Locator("h1")).ToHaveTextAsync("Перемена в школе");
        await typing.Locator(".keyboard-toggle").ClickAsync();
        await typing.Locator(".hands-toggle").ClickAsync();
        await Assertions.Expect(typing.Locator(".keyboard-wrap")).ToBeHiddenAsync();
        await Assertions.Expect(typing.Locator(".hand-left")).ToBeHiddenAsync();
        await typing.Locator("button.typing-back").ClickAsync();
        await Assertions.Expect(root.Locator("h1")).ToHaveTextAsync("Каталог текстов");
    }

    private async Task AssertFreshCatalogTab(string catalogUrl)
    {
        var otherPage = await _context.NewPageAsync();
        try
        {
            await otherPage.GotoAsync(catalogUrl);
            var otherRoot = otherPage.Locator("stepindev-typing-catalog");
            await Assertions.Expect(otherRoot.Locator("h1")).ToHaveTextAsync("Каталог текстов");
            await Assertions.Expect(otherRoot.Locator(".catalog-row.is-done")).ToHaveCountAsync(0);
            await Assertions.Expect(otherRoot.Locator(".catalog-reset")).ToHaveCountAsync(0);
            await Assertions.Expect(otherRoot.Locator("button[data-lang='ru']"))
                .ToHaveAttributeAsync("aria-selected", "true");
            await otherRoot.Locator(".catalog-row", new() { HasText = "Перемена в школе" }).ClickAsync();
            await AssertHintsVisible(otherRoot.Locator("stepindev-typing"));
        }
        finally
        {
            await otherPage.CloseAsync();
        }
    }

    private static async Task AssertHintsVisible(ILocator typing)
    {
        await Assertions.Expect(typing.Locator("h1")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".keyboard")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".hand-left .hand-svg")).ToBeVisibleAsync();
        await Assertions.Expect(typing.Locator(".hand-right .hand-svg")).ToBeVisibleAsync();
    }

    private static async Task<HudGeometry> CaptureHudGeometry(ILocator typing)
    {
        var raw = await typing.EvaluateAsync<JsonElement>(
            @"el => {
                const root = el.shadowRoot;
                const box = (node) => {
                    const rect = node.getBoundingClientRect();
                    return { left: rect.left, width: rect.width };
                };
                const stats = [...root.querySelectorAll('.hud-stat')];
                return {
                    statsHeight: root.querySelector('.hud-stats').getBoundingClientRect().height,
                    progress: box(root.querySelector('.progress')),
                    speed: box(stats[0]),
                    accuracy: box(stats[1]),
                    errors: box(stats[2]),
                };
            }");
        return new HudGeometry(
            raw.GetProperty("statsHeight").GetDouble(),
            ReadHudBox(raw.GetProperty("progress")),
            ReadHudBox(raw.GetProperty("speed")),
            ReadHudBox(raw.GetProperty("accuracy")),
            ReadHudBox(raw.GetProperty("errors")));
    }

    private static HudBox ReadHudBox(JsonElement box) =>
        new(box.GetProperty("left").GetDouble(), box.GetProperty("width").GetDouble());

    private static async Task AssertHudGeometryStable(ILocator typing, HudGeometry baseline)
    {
        var actual = await CaptureHudGeometry(typing);
        Assert.Multiple(() =>
        {
            Assert.That(actual.StatsHeight, Is.EqualTo(baseline.StatsHeight).Within(0.5));
            Assert.That(actual.Progress.Left, Is.EqualTo(baseline.Progress.Left).Within(0.5));
            Assert.That(actual.Progress.Width, Is.EqualTo(baseline.Progress.Width).Within(0.5));
            Assert.That(actual.Speed.Left, Is.EqualTo(baseline.Speed.Left).Within(0.5));
            Assert.That(actual.Speed.Width, Is.EqualTo(baseline.Speed.Width).Within(0.5));
            Assert.That(actual.Accuracy.Left, Is.EqualTo(baseline.Accuracy.Left).Within(0.5));
            Assert.That(actual.Accuracy.Width, Is.EqualTo(baseline.Accuracy.Width).Within(0.5));
            Assert.That(actual.Errors.Left, Is.EqualTo(baseline.Errors.Left).Within(0.5));
            Assert.That(actual.Errors.Width, Is.EqualTo(baseline.Errors.Width).Within(0.5));
        });
    }

    private static Task<bool> HudHasNoHorizontalOverflow(ILocator typing) =>
        typing.EvaluateAsync<bool>(
            @"el => {
                const hud = el.shadowRoot?.querySelector('.hud');
                return !!hud && hud.scrollWidth <= hud.clientWidth + 1;
            }");

    private sealed record HudBox(double Left, double Width);

    private sealed record HudGeometry(
        double StatsHeight,
        HudBox Progress,
        HudBox Speed,
        HudBox Accuracy,
        HudBox Errors);
}
