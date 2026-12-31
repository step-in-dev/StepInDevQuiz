using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[TestFixture]
public sealed class PlayerTakeE2ETests
{
    private const string StudentName = "Иван Иванов";

    private PlaywrightBrowserSession _browser = null!;
    private KestrelStudentHostFactory _factory = null!;
    private IBrowserContext _context = null!;
    private IPage _page = null!;
    private ArithmeticQuizSeed.SeededQuiz _seeded = null!;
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
    public async Task Submit_ShowsScoreAndPersistsAttempt()
    {
        await CompleteControlTake();

        var listed = await ListAttempts(_seeded.QuizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].FullName, Is.EqualTo(StudentName));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].Total, Is.EqualTo(1));
    }

    [Test]
    public async Task ReloadAfterSubmit_ShowsAlreadySubmittedGate()
    {
        await CompleteControlTake();

        await _page.ReloadAsync();

        var session = _page.Locator("stepindev-quiz-session");
        await Assertions.Expect(session.Locator(".status")).ToHaveTextAsync(
            "Вы уже отправили ответы по этой попытке. Чтобы пройти тест ещё раз, откройте его в новой вкладке.");
    }

    [Test]
    public async Task ControlMidAttemptReload_RestoresSavedProgressAndSubmits()
    {
        _seeded = await ArithmeticQuizSeed.CreateTwoQuestionControl(_factory.Services);

        await _page.GotoAsync($"{_factory.BaseAddress}/");
        await _page.Locator("#code").FillAsync(_seeded.Code);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Открыть" }).ClickAsync();
        await _page.WaitForURLAsync($"**/take/{_seeded.Code}");

        var session = _page.Locator("stepindev-quiz-session");
        await session.Locator("#fullName").FillAsync(StudentName);
        await session.Locator("button[type=submit]").ClickAsync();

        var player = _page.Locator("stepindev-player");
        var firstChoice = player.Locator(".choices label").Filter(new() { HasText = "4" });
        await firstChoice.WaitForAsync();
        var progressResponse = await _page.RunAndWaitForResponseAsync(
            () => firstChoice.ClickAsync(),
            response =>
                string.Equals(response.Request.Method, "POST", StringComparison.OrdinalIgnoreCase)
                && response.Url.Contains($"/api/quizzes/{_seeded.Code}/progress", StringComparison.Ordinal));
        if (progressResponse.Status != 204)
        {
            var body = await progressResponse.TextAsync();
            Assert.Fail($"Expected 204 from progress save, got {progressResponse.Status}: {body}");
        }

        var inProgress = await ListAttempts(_seeded.QuizId);
        Assert.That(inProgress, Has.Count.EqualTo(1));
        Assert.That(inProgress[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(inProgress[0].Correct, Is.EqualTo(1));
        Assert.That(inProgress[0].Total, Is.EqualTo(2));

        await _page.ReloadAsync();

        await Assertions.Expect(
            player.Locator(".choices label").Filter(new() { HasText = "4" }).Locator("input"))
            .ToBeCheckedAsync();
        await Assertions.Expect(session.Locator("#fullName")).ToHaveCountAsync(0);

        await player.Locator("button.next").ClickAsync();
        await player.Locator(".choices label").Filter(new() { HasText = "6" }).ClickAsync();
        await ConfirmSubmit(player);
        await Assertions.Expect(player.Locator(".status")).ToContainTextAsync("Результат: 2 из 2.");

        var listed = await ListAttempts(_seeded.QuizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(2));
        Assert.That(listed[0].Total, Is.EqualTo(2));
    }

    [Test]
    public async Task MixedQuestionTypesAndImage_LoadsImageAndGradesAllFiveTypes()
    {
        var mixed = await MixedQuizSeed.Create(_factory.Services);
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{mixed.Code}");

        var session = _page.Locator("stepindev-quiz-session");
        await session.Locator("#fullName").FillAsync(StudentName);
        await session.Locator("button[type=submit]").ClickAsync();

        var player = _page.Locator("stepindev-player");
        await E2EAssertions.AssertPromptImageLoaded(player);
        await player.Locator(".choices label").Filter(new() { HasText = MixedQuizSeed.SingleCorrect }).ClickAsync();

        await AdvanceTo(player, "input[type=checkbox]");
        await player.Locator(".choices label").Filter(new() { HasText = MixedQuizSeed.MultipleFirst }).ClickAsync();
        await player.Locator(".choices label").Filter(new() { HasText = MixedQuizSeed.MultipleSecond }).ClickAsync();

        await AdvanceTo(player, "input[type=text]");
        await player.Locator("input[type=text]").FillAsync(MixedQuizSeed.OpenAnswer);

        await AdvanceTo(player, ".step");
        await ReorderSteps(player, MixedQuizSeed.OrderSteps);

        await AdvanceTo(player, ".match-meaning");
        await PlaceMatchingFromLastSlot(player);

        await ConfirmSubmit(player);
        await Assertions.Expect(player.Locator(".status")).ToContainTextAsync("Результат: 5 из 5.");

        var listed = await ListAttempts(mixed.QuizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Correct, Is.EqualTo(5));
        Assert.That(listed[0].Total, Is.EqualTo(5));
    }

    [Test]
    public async Task PracticeMode_SkipsGateChecksImmediatelyAndAllowsRetry()
    {
        var practice = await ArithmeticQuizSeed.Create(_factory.Services, QuizMode.Practice);
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{practice.Code}");

        var player = _page.Locator("stepindev-player");
        await Assertions.Expect(player).ToBeVisibleAsync();
        await Assertions.Expect(_page.Locator("stepindev-quiz-session").Locator("#fullName")).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator("button.submit")).ToHaveTextAsync("Проверить");

        await player.Locator(".choices label").Filter(new() { HasText = "5" }).ClickAsync();
        await player.Locator("button.submit").ClickAsync();
        await Assertions.Expect(player.Locator(".confirm-overlay")).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator(".practice-mark")).ToHaveTextAsync("Неверно");

        await player.Locator(".choices label").Filter(new() { HasText = "4" }).ClickAsync();
        await Assertions.Expect(player.Locator(".practice-mark")).ToBeHiddenAsync();
        await player.Locator("button.submit").ClickAsync();
        await Assertions.Expect(player.Locator(".practice-mark")).ToHaveTextAsync("Верно");
        await Assertions.Expect(player.Locator(".status")).ToContainTextAsync("Результат: 1 из 1.");

        await _page.ReloadAsync();
        await Assertions.Expect(player).ToBeVisibleAsync();
        await Assertions.Expect(_page.Locator("stepindev-quiz-session").Locator("#fullName")).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator("button.submit")).ToBeEnabledAsync();

        var listed = await ListAttempts(practice.QuizId);
        Assert.That(listed, Is.Empty);
    }

    private async Task CompleteControlTake()
    {
        _seeded = await ArithmeticQuizSeed.Create(_factory.Services);
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{_seeded.Code}");

        var session = _page.Locator("stepindev-quiz-session");
        await session.Locator("#fullName").FillAsync(StudentName);
        await session.Locator("button[type=submit]").ClickAsync();

        var player = _page.Locator("stepindev-player");
        await player.Locator(".choices label").Filter(new() { HasText = "4" }).ClickAsync();
        await ConfirmSubmit(player);
        await Assertions.Expect(player.Locator(".status")).ToContainTextAsync("Результат: 1 из 1.");
    }

    private async Task<IReadOnlyList<QuizAttemptSummary>> ListAttempts(Guid quizId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
        return await attempts.ListByQuizId(quizId);
    }

    private static async Task ConfirmSubmit(ILocator player)
    {
        await player.Locator("button.submit").ClickAsync();
        await player.Locator("button.confirm-ok").ClickAsync();
    }

    private static async Task AdvanceTo(ILocator player, string selector)
    {
        await player.Locator("button.next").ClickAsync();
        await player.Locator(selector).First.WaitForAsync();
    }

    private static async Task ReorderSteps(ILocator player, string[] target)
    {
        for (var targetIndex = 0; targetIndex < target.Length; targetIndex++)
        {
            var text = target[targetIndex];
            var row = player.Locator(".step").Filter(new() { HasText = text });
            var currentIndex = await IndexOfStep(player, text);
            Assert.That(currentIndex, Is.GreaterThanOrEqualTo(0), $"Не найден шаг «{text}».");
            if (currentIndex == targetIndex)
            {
                continue;
            }

            await row.FocusAsync();
            if (targetIndex == 0)
            {
                await row.PressAsync("Home");
                continue;
            }

            while (currentIndex > targetIndex)
            {
                await row.PressAsync("ArrowUp");
                currentIndex--;
            }

            while (currentIndex < targetIndex)
            {
                await row.PressAsync("ArrowDown");
                currentIndex++;
            }
        }
    }

    private static async Task<int> IndexOfStep(ILocator player, string text)
    {
        var steps = player.Locator(".step");
        var count = await steps.CountAsync();
        for (var index = 0; index < count; index++)
        {
            var stepText = (await steps.Nth(index).InnerTextAsync()).Trim();
            if (stepText.Contains(text, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static async Task PlaceMatchingFromLastSlot(ILocator player)
    {
        var pairs = MixedQuizSeed.MatchingPairs;
        for (var index = pairs.Length - 1; index >= 0; index--)
        {
            var meaning = pairs[index].Meaning;
            var card = player.Locator(".match-meaning").Filter(new() { HasText = meaning });
            await card.FocusAsync();
            for (var press = 0; press <= index; press++)
            {
                await card.PressAsync("ArrowDown");
            }
        }
    }
}
