using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizImageServiceTests
{
    [Test]
    public async Task Store_PersistsAndReturnsInfo()
    {
        var images = new FakeQuizImageRepository();
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var service = new QuizImageService(images, time);

        var info = await service.Store(TestImages.TinyPng);

        Assert.That(info.Width, Is.EqualTo(1));
        Assert.That(info.Height, Is.EqualTo(1));
        Assert.That(await images.Exists(info.Id), Is.True);
        var loaded = await service.GetById(info.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.Data, Is.EqualTo(TestImages.TinyPng));
    }

    [Test]
    public async Task Save_RejectsMissingImageId()
    {
        var repository = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var service = new QuizService(repository, images, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var existing = await service.GetById(id);

        var ex = Assert.ThrowsAsync<InvalidQuizException>(() => service.Save(existing with
        {
            Title = "With missing image",
            Questions =
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Prompt",
                    QuestionType.OpenText,
                    "a",
                    [],
                    ImageId: new string('a', 64))
            ]
        }));

        Assert.That(ex!.Message, Does.Contain("не найдено"));
    }

    [Test]
    public async Task Save_RejectsMalformedImageIdWithIntegrityMessage()
    {
        var repository = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);
        var service = new QuizService(repository, images, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await service.Create();
        var existing = await service.GetById(id);

        var ex = Assert.ThrowsAsync<InvalidQuizException>(() => service.Save(existing with
        {
            Title = "Bad image id",
            Questions =
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Prompt",
                    QuestionType.OpenText,
                    "a",
                    [],
                    ImageId: "not-a-hash")
            ]
        }));

        Assert.That(ex!.Message, Does.Contain("идентификатор изображения"));
        Assert.That(ex.Message, Does.Not.Contain("не найдено"));
    }

    [Test]
    public void SameEditableContent_DetectsImageIdChange()
    {
        var questionId = Guid.NewGuid();
        var left = new QuestionContent(questionId, "P", QuestionType.OpenText, "a", []);
        var right = left with { ImageId = new string('b', 64) };
        var quizId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var a = new QuizContent(quizId, "T", "AAAAAA", now, now, [left]);
        var b = new QuizContent(quizId, "T", "AAAAAA", now, now, [right]);

        Assert.That(QuizEditHistory.SameEditableContent(a, b), Is.False);
        Assert.That(QuizEditHistory.SameEditableContent(a, a), Is.True);
    }
}
