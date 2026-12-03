using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[TestFixture]
[NonParallelizable]
public sealed class PlayerTakeE2ETests
{
    private const string StudentName = "Иван Иванов";
    private const string ChromiumInstallHint =
        "pwsh bin/Debug/net10.0/playwright.ps1 install chromium";

    private static IPlaywright? _playwright;
    private static IBrowser? _browser;

    private KestrelStudentHostFactory _factory = null!;
    private IBrowserContext _context = null!;
    private IPage _page = null!;
    private ArithmeticQuizSeed.SeededQuiz _seeded = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        KestrelStudentHostFactory.EnsurePlayerDist();
        try
        {
            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = true });
        }
        catch (Exception ex)
        {
            Assert.Fail($"{ChromiumInstallHint} ({ex.Message})");
        }
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        Assert.That(_browser, Is.Not.Null);
        _factory = new KestrelStudentHostFactory();
        _seeded = await ArithmeticQuizSeed.Create(_factory.Services);
        _context = await _browser!.NewContextAsync();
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
    public async Task Submit_ShowsScoreAndPersistsAttempt()
    {
        await CompleteControlTake();

        await using var scope = _factory.Services.CreateAsyncScope();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptService>();
        var listed = await attempts.ListByQuizId(_seeded.QuizId);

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

    private async Task CompleteControlTake()
    {
        await _page.GotoAsync($"{_factory.BaseAddress}/take/{_seeded.Code}");

        var session = _page.Locator("stepindev-quiz-session");
        await session.Locator("#fullName").FillAsync(StudentName);
        await session.Locator("button[type=submit]").ClickAsync();

        var player = _page.Locator("stepindev-player");
        await player.Locator(".choices label").Filter(new() { HasText = "4" }).ClickAsync();
        await player.Locator("button.submit").ClickAsync();
        await player.Locator("button.confirm-ok").ClickAsync();
        await Assertions.Expect(player.Locator(".status")).ToContainTextAsync("Результат: 1 из 1.");
    }
}
