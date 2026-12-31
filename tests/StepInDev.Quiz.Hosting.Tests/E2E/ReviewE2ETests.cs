using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

[TestFixture]
public sealed class ReviewE2ETests
{
    private const string FirstStudent = "Анна Петрова";
    private const string SecondStudent = "Борис Смирнов";

    private PlaywrightBrowserSession _browser = null!;
    private KestrelReviewHostFactory _factory = null!;
    private IBrowserContext _context = null!;
    private IPage _page = null!;
    private PlaywrightPageDiagnostics? _diagnostics;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new KestrelReviewHostFactory();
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
    public async Task ReviewPage_LoadsReportImageTogglesOverlaysAndStepsQuestions()
    {
        var seeded = await SeedReviewQuiz();
        await _page.GotoAsync(
            $"{_factory.BaseAddress}/review/{seeded.QuizId}?token={KestrelReviewHostFactory.AccessToken}");

        var review = _page.Locator("stepindev-quiz-review");
        var stats = review.Locator(".stats");
        await Assertions.Expect(stats).ToContainTextAsync("Верно 1");
        await Assertions.Expect(stats).ToContainTextAsync("Неверно 1");
        await Assertions.Expect(stats).ToContainTextAsync("50% верно");
        await AssertPageDoesNotContain(FirstStudent, SecondStudent);
        await E2EAssertions.AssertPromptImageLoaded(review);

        var wrongToggle = review.GetByRole(AriaRole.Button, new() { Name = "Частая ошибка" });
        var correctToggle = review.GetByRole(AriaRole.Button, new() { Name = "Верный ответ" });
        await wrongToggle.ClickAsync();
        await Assertions.Expect(wrongToggle).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(review.Locator(".is-review-wrong")).ToBeVisibleAsync();
        await Assertions.Expect(review.Locator(".is-review-wrong")).ToContainTextAsync(seeded.WrongChoice);

        await correctToggle.ClickAsync();
        await Assertions.Expect(correctToggle).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(review.Locator(".is-review-correct")).ToBeVisibleAsync();
        await Assertions.Expect(review.Locator(".is-review-correct")).ToContainTextAsync(seeded.CorrectChoice);

        await review.GetByRole(AriaRole.Button, new() { Name = "Далее" }).ClickAsync();
        await Assertions.Expect(review.Locator(".progress")).ToHaveTextAsync("Вопрос 2 из 2");
        await Assertions.Expect(wrongToggle).ToBeDisabledAsync();

        await review.GetByRole(AriaRole.Button, new() { Name = "Назад" }).ClickAsync();
        await Assertions.Expect(review.Locator(".progress")).ToHaveTextAsync("Вопрос 1 из 2");
        await E2EAssertions.AssertPromptImageLoaded(review);
    }

    private async Task<SeededReview> SeedReviewQuiz()
    {
        Guid quizId;
        Guid firstQuestionId;
        Guid secondQuestionId;
        Guid firstCorrectId;
        Guid firstWrongId;
        Guid secondCorrectId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
            var images = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
            var stored = await images.Store(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
            firstQuestionId = Guid.NewGuid();
            secondQuestionId = Guid.NewGuid();
            firstCorrectId = Guid.NewGuid();
            firstWrongId = Guid.NewGuid();
            secondCorrectId = Guid.NewGuid();
            quizId = await quizService.Create();
            var existing = await quizService.GetById(quizId);
            var now = DateTimeOffset.UtcNow;
            await quizService.Save(new QuizContent(
                quizId,
                "Арифметика",
                existing.Code,
                now,
                now,
                [
                    new QuestionContent(
                        firstQuestionId,
                        "2 + 2?",
                        QuestionType.SingleChoice,
                        string.Empty,
                        [
                            new ChoiceContent(firstCorrectId, "4", true),
                            new ChoiceContent(firstWrongId, "5", false)
                        ],
                        ImageId: stored.Id),
                    new QuestionContent(
                        secondQuestionId,
                        "3 + 3?",
                        QuestionType.SingleChoice,
                        string.Empty,
                        [
                            new ChoiceContent(secondCorrectId, "6", true),
                            new ChoiceContent(Guid.NewGuid(), "7", false)
                        ])
                ],
                QuestionShuffle: QuestionShuffle.None));
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var quizzes = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
            var quiz = await quizzes.GetById(quizId) ?? throw new InvalidOperationException();
            var snapshot = QuizSnapshotBuilder.FromQuiz(quiz);
            var at = DateTimeOffset.UtcNow;
            await AddSubmitted(
                scope.ServiceProvider,
                quizId,
                FirstStudent,
                at,
                snapshot,
                new QuizSubmission(
                [
                    new SubmittedAnswer(firstQuestionId, [firstCorrectId], null),
                    new SubmittedAnswer(secondQuestionId, [secondCorrectId], null)
                ]),
                new QuizGrade(
                    2,
                    2,
                    [
                        new QuestionGrade(firstQuestionId, true),
                        new QuestionGrade(secondQuestionId, true)
                    ]));
            await AddSubmitted(
                scope.ServiceProvider,
                quizId,
                SecondStudent,
                at.AddSeconds(1),
                snapshot,
                new QuizSubmission(
                [
                    new SubmittedAnswer(firstQuestionId, [firstWrongId], null),
                    new SubmittedAnswer(secondQuestionId, [secondCorrectId], null)
                ]),
                new QuizGrade(
                    1,
                    2,
                    [
                        new QuestionGrade(firstQuestionId, false),
                        new QuestionGrade(secondQuestionId, true)
                    ]));
        }

        return new SeededReview(quizId, "4", "5");
    }

    private static async Task AddSubmitted(
        IServiceProvider services,
        Guid quizId,
        string fullName,
        DateTimeOffset at,
        QuizSnapshot snapshot,
        QuizSubmission submission,
        QuizGrade grade)
    {
        var attempts = services.GetRequiredService<IQuizAttemptRepository>();
        var runs = services.GetRequiredService<IQuizRunRepository>();
        var attempt = QuizAttempt.Open(quizId, fullName, at);
        attempt.AssignRun((await runs.EnsureActiveRun(quizId, at)).Id);
        attempt.Submit(new QuizAttemptProgress(
            grade.Correct,
            grade.Total,
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            at));
        await attempts.Add(attempt);
    }

    private async Task AssertPageDoesNotContain(params string[] fragments)
    {
        var html = await _page.ContentAsync();
        var composed = await _page.EvaluateAsync<string>(
            """
            () => {
              const collect = (node) => {
                let text = '';
                if (node.nodeType === Node.TEXT_NODE) {
                  return node.textContent ?? '';
                }
                if (node instanceof Element && node.shadowRoot) {
                  text += collect(node.shadowRoot);
                }
                for (const child of node.childNodes) {
                  text += collect(child);
                }
                return text;
              };
              return collect(document.documentElement);
            }
            """);
        foreach (var fragment in fragments)
        {
            Assert.That(html, Does.Not.Contain(fragment));
            Assert.That(composed, Does.Not.Contain(fragment));
        }
    }

    private sealed record SeededReview(Guid QuizId, string CorrectChoice, string WrongChoice);
}
