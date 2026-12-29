using System.IO.Compression;
using System.Text;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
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
        var service = CreatePackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new StubTimeProvider(BaseTime));

        var document = service.Read(new MemoryStream(ZipJson(json)));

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
        var service = CreatePackageService(repo, new FakeQuizImageRepository(), time);

        var legacy = service.Read(new MemoryStream(ZipJson(json)));
        var quiz = QuizAggregate.Create(time, folderId: null, QuizMode.Practice, 15, markScaleId: null, QuestionShuffle.None);
        quiz.ReplaceContent(
            "Тест",
            [Question.Create(Guid.NewGuid(), "2+2?", QuestionType.OpenText, "4", [])],
            BaseTime);
        await repo.Add(quiz);

        var exportedBytes = await service.Export([quiz.Id], []);
        var exportedJson = ReadPackageJson(exportedBytes);

        Assert.Multiple(() =>
        {
            Assert.That(legacy.PackageTitle, Is.Null);
            Assert.That(legacy.PackageVersion, Is.Null);
            Assert.That(exportedJson, Does.Not.Contain("packageTitle"));
            Assert.That(exportedJson, Does.Not.Contain("packageVersion"));
        });
    }

    private static QuizPackageService CreatePackageService(
        FakeQuizRepository repo,
        FakeQuizImageRepository images,
        TimeProvider time) =>
        new(repo, images, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

    private static byte[] ZipJson(string packageJson)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("package.json");
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(packageJson);
        }

        return stream.ToArray();
    }

    private static string ReadPackageJson(byte[] zipBytes)
    {
        using var stream = new MemoryStream(zipBytes);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var entry = archive.GetEntry("package.json")!;
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
