using System.IO.Compression;
using System.Text;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Infrastructure;

namespace StepInDev.Quiz.Application.Tests.Support;

internal static class QuizPackageTestHelpers
{
    public static QuizPackageService CreateService(
        IQuizRepository repo,
        IQuizImageRepository images,
        TimeProvider time) =>
        new(repo, images, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

    public static byte[] ZipRawJson(string json)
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

    public static string ReadPackageJson(byte[] zipBytes)
    {
        using var stream = new MemoryStream(zipBytes);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var entry = archive.GetEntry(QuizPackageService.PackageEntryName)!;
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
