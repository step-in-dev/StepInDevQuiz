using System.IO.Compression;
using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizPackageArchive
{
    public static byte[] ZipDocument(QuizPackageDocument document)
    {
        var json = JsonSerializer.Serialize(document, QuizPackageJsonContext.Default.QuizPackageDocument);
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(QuizPackageService.PackageEntryName, CompressionLevel.Optimal);
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(json);
            }

            foreach (var (path, data) in document.Images.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var imageEntry = archive.CreateEntry(path, CompressionLevel.Optimal);
                using var stream = imageEntry.Open();
                stream.Write(data, 0, data.Length);
            }
        }

        return memory.ToArray();
    }

    public static QuizPackageDocument ReadDocument(Stream packageStream)
    {
        try
        {
            using var archive = new ZipArchive(packageStream, ZipArchiveMode.Read, leaveOpen: true);
            var entry = archive.GetEntry(QuizPackageService.PackageEntryName)
                ?? throw new InvalidQuizException("В пакете нет файла package.json.");

            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            var json = reader.ReadToEnd();
            var document = JsonSerializer.Deserialize(json, QuizPackageJsonContext.Default.QuizPackageDocument)
                ?? throw new InvalidQuizException("Не удалось прочитать пакет тестов.");

            var images = ReadImages(archive, document);
            return document with { Images = images };
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidQuizException("Файл не является пакетом тестов.", ex);
        }
        catch (JsonException ex)
        {
            throw new InvalidQuizException("Не удалось прочитать пакет тестов.", ex);
        }
    }

    private static Dictionary<string, byte[]> ReadImages(ZipArchive archive, QuizPackageDocument document)
    {
        var referencedPaths = CollectReferencedImagePaths(document);
        var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var totalBytes = 0L;
        foreach (var path in referencedPaths)
        {
            var archiveEntry = archive.GetEntry(path)
                ?? throw new InvalidQuizException($"В пакете нет изображения «{path}».");

            if (archiveEntry.Length > QuizLimits.MaxImageBytes)
            {
                throw new InvalidQuizException("Изображение больше 2 МБ.");
            }

            using var stream = archiveEntry.Open();
            var data = ReadCapped(stream, QuizLimits.MaxImageBytes);
            totalBytes += data.Length;
            if (totalBytes > QuizLimits.MaxPackageImageBytes)
            {
                throw new InvalidQuizException("Слишком много изображений в пакете.");
            }

            images[path] = data;
        }

        return images;
    }

    private static HashSet<string> CollectReferencedImagePaths(QuizPackageDocument document)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var imagePath in (document.Quizzes ?? [])
                     .SelectMany(quiz => quiz.Questions ?? [])
                     .Select(question => question.Image))
        {
            if (string.IsNullOrWhiteSpace(imagePath))
            {
                continue;
            }

            if (!imagePath.StartsWith(QuizPackageService.ImagesFolderPrefix, StringComparison.Ordinal)
                || imagePath.Length <= QuizPackageService.ImagesFolderPrefix.Length
                || imagePath.Contains("..", StringComparison.Ordinal)
                || imagePath.Contains('\\', StringComparison.Ordinal))
            {
                throw new InvalidQuizException($"В пакете нет изображения «{imagePath}».");
            }

            paths.Add(imagePath);
        }

        return paths;
    }

    private static byte[] ReadCapped(Stream stream, int maxBytes)
    {
        using var memory = new MemoryStream(Math.Min(maxBytes, 64 * 1024));
        var buffer = new byte[8192];
        var total = 0;
        while (true)
        {
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                throw new InvalidQuizException("Изображение больше 2 МБ.");
            }

            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }
}
