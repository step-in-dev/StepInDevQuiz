using System.IO.Compression;
using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.QuizDocxTestHelpers;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class OpenTextPackageAndDocxTests
{
    [Test]
    public async Task Package_RoundTripsOpenTextRule()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var source = new FakeQuizRepository();
        var quizService = new QuizService(source, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var package = new QuizPackageService(source, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var quizId = await quizService.Create();
        var rule = new OpenTextRule(
            OpenTextMode.Numeric,
            NumericTolerance: 0.01m,
            AdditionalAcceptedAnswers: ["42,0"]);
        await quizService.Save(new QuizContent(
            quizId,
            "Число",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Сколько?",
                    QuestionType.OpenText,
                    "42",
                    [],
                    OpenTextRule: rule)
            ]));

        var bytes = await package.Export([quizId], []);
        var target = new FakeQuizRepository();
        var targetPackage = new QuizPackageService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        await using var stream = new MemoryStream(bytes);
        var document = targetPackage.Read(stream);
        var imported = await targetPackage.Import(document, SelectAll(document));
        var loaded = await new QuizService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time)
            .GetById(imported.QuizIds[0]);

        var loadedRule = loaded.Questions[0].OpenTextRule;
        Assert.That(loadedRule, Is.Not.Null);
        Assert.That(loadedRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(loadedRule.NumericTolerance, Is.EqualTo(0.01m));
        Assert.That(loadedRule.AdditionalAcceptedAnswers, Does.Contain("42,0"));
    }

    [Test]
    public async Task Package_ImportsLegacyDocumentWithoutOpenTextRule()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var json =
            """
            {
              "format": "stepindev.quiz.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00+00:00",
              "folders": [],
              "quizzes": [
                {
                  "title": "Старый",
                  "questions": [
                    {
                      "prompt": "Столица?",
                      "type": "OpenText",
                      "acceptedAnswer": "Париж",
                      "choices": [],
                      "points": 1
                    }
                  ]
                }
              ]
            }
            """;
        var target = new FakeQuizRepository();
        var package = new QuizPackageService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var document = package.Read(new MemoryStream(ZipRawJson(json)));
        var imported = await package.Import(document, SelectAll(document));
        var loaded = await new QuizService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time)
            .GetById(imported.QuizIds[0]);

        Assert.That(loaded.Questions[0].AcceptedAnswer, Is.EqualTo("Париж"));
        Assert.That(loaded.Questions[0].OpenTextRule, Is.Null);
    }

    [Test]
    public void Docx_FormatsSynonymsAndNumericTolerance()
    {
        var quiz = CreateQuiz(
            "Ключ",
            Question.Create(
                Guid.NewGuid(),
                "Число π",
                QuestionType.OpenText,
                "3.14",
                [],
                openTextRule: new OpenTextRule(
                    OpenTextMode.Numeric,
                    NumericTolerance: 0.01m,
                    AdditionalAcceptedAnswers: ["3,14"])));

        var document = new QuizDocxDocumentBuilder(new Random(1)).Build(quiz);
        var answer = QuizDocxPlainText.Flatten(document.Answers[0].Segments);
        Assert.That(answer, Does.Contain("3.14"));
        Assert.That(answer, Does.Contain("±"));
        Assert.That(answer, Does.Contain("3,14"));
        Assert.That(answer, Does.Contain("также"));
    }

    private static QuizPackageImportSelection SelectAll(QuizPackageDocument document)
    {
        var quizzes = document.Quizzes ?? [];
        return new QuizPackageImportSelection(Enumerable.Range(0, quizzes.Count).ToList(), []);
    }

    private static byte[] ZipRawJson(string json)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(QuizPackageService.PackageEntryName);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(json);
        }

        return memory.ToArray();
    }
}
