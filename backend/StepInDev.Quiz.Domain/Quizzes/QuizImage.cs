using System.Buffers.Binary;
using System.Security.Cryptography;

namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class QuizImage
{
    public const string PngContentType = "image/png";
    public const string JpegContentType = "image/jpeg";
    public const int IdLength = 64;

    private const string UnreadableDimensionsMessage = "Не удалось прочитать размеры изображения.";
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] IhdrType = "IHDR"u8.ToArray();

    private QuizImage()
    {
    }

    public string Id { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public int Width { get; private set; }

    public int Height { get; private set; }

    public byte[] Data { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public static QuizImage Create(byte[] data, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Length == 0)
        {
            throw new InvalidQuizException("Изображение пустое.");
        }

        if (data.Length > QuizLimits.MaxImageBytes)
        {
            throw new InvalidQuizException("Изображение больше 2 МБ.");
        }

        var (contentType, width, height) = Inspect(data);
        EnsureDimensionWithinLimit(width);
        EnsureDimensionWithinLimit(height);
        var id = ComputeId(data);

        return new QuizImage
        {
            Id = id,
            ContentType = contentType,
            Width = width,
            Height = height,
            Data = data,
            CreatedAt = now
        };
    }

    public static string ComputeId(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
    }

    public static bool IsValidId(string? imageId)
    {
        if (imageId is null)
        {
            return true;
        }

        if (imageId.Length != IdLength)
        {
            return false;
        }

        foreach (var c in imageId)
        {
            var isHex = c is (>= '0' and <= '9') or (>= 'a' and <= 'f');
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }

    public static string FileExtension(string contentType)
    {
        return contentType switch
        {
            PngContentType => "png",
            JpegContentType => "jpg",
            _ => throw new InvalidQuizException("Поддерживаются только изображения PNG и JPEG.")
        };
    }

    private static (string ContentType, int Width, int Height) Inspect(byte[] data)
    {
        if (StartsWith(data, PngSignature))
        {
            var (width, height) = ReadPngDimensions(data);
            return (PngContentType, width, height);
        }

        if (StartsWith(data, JpegSignature))
        {
            var (width, height) = ReadJpegDimensions(data);
            return (JpegContentType, width, height);
        }

        throw new InvalidQuizException("Поддерживаются только изображения PNG и JPEG.");
    }

    private static bool StartsWith(byte[] data, byte[] signature)
    {
        if (data.Length < signature.Length)
        {
            return false;
        }

        for (var i = 0; i < signature.Length; i++)
        {
            if (data[i] != signature[i])
            {
                return false;
            }
        }

        return true;
    }

    private static (int Width, int Height) ReadPngDimensions(byte[] data)
    {
        // signature (8) + length (4) + "IHDR" (4) + width (4) + height (4)
        if (data.Length < 24)
        {
            throw new InvalidQuizException(UnreadableDimensionsMessage);
        }

        if (!data.AsSpan(12, 4).SequenceEqual(IhdrType))
        {
            throw new InvalidQuizException(UnreadableDimensionsMessage);
        }

        var chunkLength = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(8, 4));
        // IHDR data is always 13 bytes (width, height, bit depth, color, …).
        if (chunkLength != 13)
        {
            throw new InvalidQuizException(UnreadableDimensionsMessage);
        }

        var width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20, 4));
        EnsurePositiveDimension(width);
        EnsurePositiveDimension(height);
        return (width, height);
    }

    private static (int Width, int Height) ReadJpegDimensions(byte[] data)
    {
        var index = 2;
        while (index + 9 < data.Length)
        {
            if (data[index] != 0xFF)
            {
                throw new InvalidQuizException(UnreadableDimensionsMessage);
            }

            var marker = data[index + 1];
            // Soft markers without length: restart / padding
            if (IsStandaloneJpegMarker(marker))
            {
                index += 2;
                continue;
            }

            if (index + 3 >= data.Length)
            {
                throw new InvalidQuizException(UnreadableDimensionsMessage);
            }

            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(index + 2, 2));
            if (segmentLength < 2 || index + 2 + segmentLength > data.Length)
            {
                throw new InvalidQuizException(UnreadableDimensionsMessage);
            }

            if (IsStartOfFrameMarker(marker))
            {
                return ReadStartOfFrameDimensions(data, index, segmentLength);
            }

            index += 2 + segmentLength;
        }

        throw new InvalidQuizException(UnreadableDimensionsMessage);
    }

    private static bool IsStandaloneJpegMarker(byte marker) =>
        marker is 0x00 or 0x01 or (>= 0xD0 and <= 0xD9);

    // SOF0–SOF3, SOF5–SOF7, SOF9–SOF11, SOF13–SOF15 (baseline / progressive)
    private static bool IsStartOfFrameMarker(byte marker)
    {
        if (marker is < 0xC0 or > 0xCF)
        {
            return false;
        }

        return marker is not (0xC4 or 0xC8 or 0xCC);
    }

    private static (int Width, int Height) ReadStartOfFrameDimensions(byte[] data, int index, ushort segmentLength)
    {
        if (segmentLength < 7)
        {
            throw new InvalidQuizException(UnreadableDimensionsMessage);
        }

        var height = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(index + 5, 2));
        var width = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(index + 7, 2));
        EnsurePositiveDimension(width);
        EnsurePositiveDimension(height);
        return (width, height);
    }

    private static void EnsurePositiveDimension(int value)
    {
        if (value <= 0)
        {
            throw new InvalidQuizException(UnreadableDimensionsMessage);
        }
    }

    private static void EnsureDimensionWithinLimit(int value)
    {
        if (value > QuizLimits.MaxImageEdgePixels)
        {
            throw new InvalidQuizException(
                $"Сторона изображения не больше {QuizLimits.MaxImageEdgePixels} пикселей.");
        }
    }
}
