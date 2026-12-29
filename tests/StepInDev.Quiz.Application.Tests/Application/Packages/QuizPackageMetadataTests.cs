using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application.Packages;

[TestFixture]
public sealed class QuizPackageMetadataTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 29, 16, 49, 0, TimeSpan.Zero);

    [Test]
    public void Read_OptionalPackageMetadata_DeserializesAndIgnoresUnknownPackageId()
    {
        const string json = """
            {
              "format": "stepindev.quiz.package",
              "version": 2,
              "exportedAt": "2026-12-29T16:49:00Z",
              "packageId": "informatics-rb-quizzes",
              "packageTitle": "Основы Python — тесты",
              "packageVersion": "v1.2.0",
              "folders": ["Основы Python"],
              "quizzes": []
            }
            """;
        var service = QuizPackageTestHelpers.CreateService(
            new FakeQuizRepository(),
            new FakeQuizImageRepository(),
            new StubTimeProvider(BaseTime));

        var document = service.Read(new MemoryStream(QuizPackageTestHelpers.ZipRawJson(json)));

        Assert.Multiple(() =>
        {
            Assert.That(document.PackageTitle, Is.EqualTo("Основы Python — тесты"));
            Assert.That(document.PackageVersion, Is.EqualTo("v1.2.0"));
            Assert.That(document.ExportedAt, Is.EqualTo(BaseTime));
        });
    }

    [Test]
    public async Task Read_LegacyPackageWithoutMetadata_LeavesFieldsNull_AndExportOmitsThem()
    {
        const string json = """
            {
              "format": "stepindev.quiz.package",
              "version": 2,
              "exportedAt": "2026-10-10T12:00:00Z",
              "folders": ["7 класс"],
              "quizzes": []
            }
            """;
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeQuizRepository();
        var service = QuizPackageTestHelpers.CreateService(repo, new FakeQuizImageRepository(), time);

        var legacy = service.Read(new MemoryStream(QuizPackageTestHelpers.ZipRawJson(json)));
        var quiz = QuizAggregate.Create(time, folderId: null, QuizMode.Practice, 15, markScaleId: null, QuestionShuffle.None);
        quiz.ReplaceContent(
            "Тест",
            [Question.Create(Guid.NewGuid(), "2+2?", QuestionType.OpenText, "4", [])],
            BaseTime);
        await repo.Add(quiz);

        var exportedBytes = await service.Export([quiz.Id], []);
        var exportedJson = QuizPackageTestHelpers.ReadPackageJson(exportedBytes);

        Assert.Multiple(() =>
        {
            Assert.That(legacy.PackageTitle, Is.Null);
            Assert.That(legacy.PackageVersion, Is.Null);
            Assert.That(exportedJson, Does.Not.Contain("packageTitle"));
            Assert.That(exportedJson, Does.Not.Contain("packageVersion"));
        });
    }
}
