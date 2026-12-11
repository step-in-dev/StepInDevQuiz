using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptDetailImageTests
{
    [Test]
    public async Task GetDetail_MapsQuestionImageIdsForQuestionsWithImages()
    {
        var host = new QuizTestHarness();
        var image = QuizImage.Create(TestImages.TinyPng, host.Time.UtcNow);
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
        var image1 = QuizImage.Create(TestImages.TinyPng, host.Time.UtcNow);
        var image2 = QuizImage.Create(TestImages.TinyJpeg, host.Time.UtcNow.AddSeconds(1));
        Assert.That(image2.Id, Is.Not.EqualTo(image1.Id));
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
