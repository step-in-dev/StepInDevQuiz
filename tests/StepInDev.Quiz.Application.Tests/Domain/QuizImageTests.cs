using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class QuizImageTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void Create_AcceptsPngAndReadsDimensions()
    {
        var image = QuizImage.Create(TestImages.TinyPng, Now);

        Assert.That(image.ContentType, Is.EqualTo(QuizImage.PngContentType));
        Assert.That(image.Width, Is.EqualTo(1));
        Assert.That(image.Height, Is.EqualTo(1));
        Assert.That(image.Id, Has.Length.EqualTo(QuizImage.IdLength));
        Assert.That(QuizImage.IsValidId(image.Id), Is.True);
        Assert.That(image.Data, Is.EqualTo(TestImages.TinyPng));
    }

    [Test]
    public void Create_AcceptsJpegAndReadsDimensions()
    {
        var image = QuizImage.Create(TestImages.TinyJpeg, Now);

        Assert.That(image.ContentType, Is.EqualTo(QuizImage.JpegContentType));
        Assert.That(image.Width, Is.GreaterThan(0));
        Assert.That(image.Height, Is.GreaterThan(0));
        Assert.That(QuizImage.IsValidId(image.Id), Is.True);
    }

    [Test]
    public void Create_RejectsUnsupportedFormat()
    {
        var ex = Assert.Throws<InvalidQuizException>(() =>
            QuizImage.Create([0x00, 0x01, 0x02, 0x03], Now));

        Assert.That(ex!.Message, Does.Contain("PNG и JPEG"));
    }

    [Test]
    public void Create_RejectsOversizedPayload()
    {
        var oversized = new byte[QuizLimits.MaxImageBytes + 1];
        oversized[0] = 0x89;
        oversized[1] = 0x50;
        oversized[2] = 0x4E;
        oversized[3] = 0x47;

        var ex = Assert.Throws<InvalidQuizException>(() => QuizImage.Create(oversized, Now));

        Assert.That(ex!.Message, Does.Contain("2 МБ"));
    }

    [Test]
    public void Create_RejectsOversizedDimensions()
    {
        var forged = TestImages.PngHeader(QuizLimits.MaxImageEdgePixels + 1, 1);

        var ex = Assert.Throws<InvalidQuizException>(() => QuizImage.Create(forged, Now));

        Assert.That(ex!.Message, Does.Contain($"{QuizLimits.MaxImageEdgePixels}"));
    }

    [Test]
    public void Create_RejectsPngWithoutIhdrChunk()
    {
        var forged = TestImages.PngHeader(1, 1, "xxxx"u8);

        var ex = Assert.Throws<InvalidQuizException>(() => QuizImage.Create(forged, Now));

        Assert.That(ex!.Message, Does.Contain("размеры"));
    }

    [Test]
    public void IsValidId_Requires64LowerHexOrNull()
    {
        Assert.That(QuizImage.IsValidId(null), Is.True);
        Assert.That(QuizImage.IsValidId(new string('a', 64)), Is.True);
        Assert.That(QuizImage.IsValidId(new string('A', 64)), Is.False);
        Assert.That(QuizImage.IsValidId(new string('g', 64)), Is.False);
        Assert.That(QuizImage.IsValidId("abc"), Is.False);
    }

    [Test]
    public void ReplaceContent_RejectsMalformedImageId()
    {
        var time = new StubTimeProvider(Now);
        var quiz = QuizAggregate.Create(time);

        var question = Question.Create(
            Guid.NewGuid(),
            "Prompt",
            QuestionType.OpenText,
            "answer",
            [],
            new QuestionOptions(ImageId: "not-a-hash"));

        var ex = Assert.Throws<InvalidQuizException>(() =>
            quiz.ReplaceContent("Title", [question], Now));

        Assert.That(ex!.Message, Does.Contain("идентификатор изображения"));
    }
}
