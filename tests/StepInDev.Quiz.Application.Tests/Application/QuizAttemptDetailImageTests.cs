using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptDetailImageTests
{
    private static readonly byte[] MinimalPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    [Test]
    public async Task GetDetail_MapsQuestionImageIdsForQuestionsWithImages()
    {
        var host = new QuizTestHarness();
        var image = QuizImage.Create(MinimalPng, host.Time.UtcNow);
        host.Images.Seed(image);

        var qWithImage = Guid.NewGuid();
        var qWithoutImage = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "With Images",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(qWithImage, "Q1", QuestionType.OpenText, "A1", [], ImageId: image.Id),
                new QuestionContent(qWithoutImage, "Q2", QuestionType.OpenText, "A2", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Иван"));
        var detail = await host.AttemptService.GetDetail(created.AttemptId);

        Assert.That(detail.QuestionImageIds, Is.Not.Null);
        Assert.That(detail.QuestionImageIds!, Has.Count.EqualTo(1));
        Assert.That(detail.QuestionImageIds![qWithImage], Is.EqualTo(image.Id));
        Assert.That(detail.QuestionImageIds.ContainsKey(qWithoutImage), Is.False);
    }

    [Test]
    public async Task GetDetail_ReflectsPostAttemptQuizImageEdits()
    {
        var host = new QuizTestHarness();
        var image1 = QuizImage.Create(MinimalPng, host.Time.UtcNow);
        var image2 = QuizImage.Create(MinimalPng, host.Time.UtcNow.AddSeconds(1));
        host.Images.Seed(image1);
        host.Images.Seed(image2);

        var q1 = Guid.NewGuid();
        var q2 = Guid.NewGuid();
        var q3 = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Editable",
            "AAAA2C",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(q1, "Q1", QuestionType.OpenText, "A1", [], ImageId: image1.Id),
                new QuestionContent(q2, "Q2", QuestionType.OpenText, "A2", [], ImageId: image1.Id),
                new QuestionContent(q3, "Q3", QuestionType.OpenText, "A3", [], ImageId: image1.Id)
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Мария"));

        // Edit quiz after attempt: remove q1 image, replace q2 image, delete q3.
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Editable",
            "AAAA2C",
            host.Time.UtcNow,
            host.Time.UtcNow.AddMinutes(1),
            [
                new QuestionContent(q1, "Q1", QuestionType.OpenText, "A1", []),
                new QuestionContent(q2, "Q2", QuestionType.OpenText, "A2", [], ImageId: image2.Id)
            ]));

        var detail = await host.AttemptService.GetDetail(created.AttemptId);

        Assert.That(detail.QuestionImageIds, Is.Not.Null);
        Assert.That(detail.QuestionImageIds!, Has.Count.EqualTo(1));
        Assert.That(detail.QuestionImageIds![q2], Is.EqualTo(image2.Id));
        Assert.That(detail.QuestionImageIds.ContainsKey(q1), Is.False);
        Assert.That(detail.QuestionImageIds.ContainsKey(q3), Is.False);
    }

    [Test]
    public async Task GetDetail_ReturnsNullQuestionImageIds_WhenQuizHasNoImagesOrIsMissing()
    {
        var host = new QuizTestHarness();
        var q1 = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "No Images",
            "AAAA2D",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [new QuestionContent(q1, "Q1", QuestionType.OpenText, "A1", [])]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Пётр"));
        var detailNoImages = await host.AttemptService.GetDetail(created.AttemptId);
        Assert.That(detailNoImages.QuestionImageIds, Is.Null);

        await host.QuizService.Delete(quizId);
        var detailMissingQuiz = await host.AttemptService.GetDetail(created.AttemptId);
        Assert.That(detailMissingQuiz.QuestionImageIds, Is.Null);
    }
}
