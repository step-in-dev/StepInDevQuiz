using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizTakingImageTests
{
    [Test]
    public async Task GetStudentDocument_IncludesRelativeImageSrc()
    {
        var (taking, code, imageId) = await SeedQuizWithImage(collectStudentInfo: false);

        var document = await taking.GetStudentDocument(code);

        var image = document.Questions[0].Image;
        Assert.That(image, Is.Not.Null);
        Assert.That(image!.Src, Is.EqualTo($"images/{imageId}"));
        Assert.That(image.Width, Is.EqualTo(1));
        Assert.That(image.Height, Is.EqualTo(1));
    }

    [Test]
    public async Task GetImage_ReturnsBytesForReferencedImage()
    {
        var (taking, code, imageId) = await SeedQuizWithImage(collectStudentInfo: false);

        var image = await taking.GetImage(code, imageId);

        Assert.That(image.Data, Is.EqualTo(TestImages.TinyPng));
        Assert.That(image.ContentType, Is.EqualTo(QuizImage.PngContentType));
    }

    [Test]
    public async Task GetImage_RejectsUnreferencedImageId()
    {
        var (taking, code, _) = await SeedQuizWithImage(collectStudentInfo: false);
        var other = QuizImage.Create(TestImages.TinyJpeg, DateTimeOffset.UtcNow);

        Assert.ThrowsAsync<QuizNotFoundException>(() => taking.GetImage(code, other.Id));
    }

    [Test]
    public async Task GetImage_RejectsNotReadyQuiz()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var quizService = new QuizService(repository, images, time);
        var imageService = new QuizImageService(images, time);
        var stored = await imageService.Store(TestImages.TinyPng);
        var taking = new QuizTakingService(
            repository,
            images,
            new QuizAttemptService(
                repository,
                new FakeQuizAttemptRepository(),
                new FakeTakingPreferencesStore(new TakingPreferences(CollectStudentInfo: false)),
                time));

        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        await quizService.Save(existing with
        {
            Title = "Not ready",
            Questions =
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", false),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ],
                    ImageId: stored.Id)
            ]
        });

        Assert.ThrowsAsync<QuizNotReadyException>(() => taking.GetImage(existing.Code, stored.Id));
    }

    private static async Task<(QuizTakingService Taking, string Code, string ImageId)> SeedQuizWithImage(
        bool collectStudentInfo)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var quizService = new QuizService(repository, images, time);
        var imageService = new QuizImageService(images, time);
        var stored = await imageService.Store(TestImages.TinyPng);
        var attemptService = new QuizAttemptService(
            repository,
            new FakeQuizAttemptRepository(),
            new FakeTakingPreferencesStore(new TakingPreferences(CollectStudentInfo: collectStudentInfo)),
            time);
        var taking = new QuizTakingService(repository, images, attemptService);

        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        await quizService.Save(existing with
        {
            Title = "With image",
            Questions =
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "What is shown?",
                    QuestionType.OpenText,
                    "pixel",
                    [],
                    ImageId: stored.Id)
            ],
            OverrideTakingSettings = true,
            CollectStudentInfo = collectStudentInfo,
            TimeLimitMinutes = null
        });

        return (taking, existing.Code, stored.Id);
    }
}
