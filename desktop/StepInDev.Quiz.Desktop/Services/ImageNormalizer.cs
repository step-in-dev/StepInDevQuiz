using SkiaSharp;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Services;

public static class ImageNormalizer
{
    public const int MaxSourceBytes = 25 * 1024 * 1024;
    /// <summary>
    /// Reject before full decode so a tiny file with huge intrinsic size cannot OOM.
    /// Matches stored/import max edge; worst-case RGBA decode stays ~64 MB, not ~1 GB.
    /// </summary>
    public const int MaxSourceEdgePixels = QuizLimits.MaxImageEdgePixels;
    /// <summary>Extra guard when both edges are under the max but the product is still huge.</summary>
    public const int MaxSourcePixels = 12_000_000;
    public const int MaxLongEdgePx = 1600;
    public const int JpegQuality = 85;
    private const string OpenImageFailedMessage = "Не удалось открыть изображение.";

    public static void EnsureSourceFileSize(long byteLength)
    {
        if (byteLength <= 0)
        {
            throw new InvalidQuizException("Изображение пустое.");
        }

        if (byteLength > MaxSourceBytes)
        {
            throw new InvalidQuizException("Файл слишком большой.");
        }
    }

    public static byte[] Normalize(byte[] source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source.Length == 0)
        {
            throw new InvalidQuizException("Изображение пустое.");
        }

        if (source.Length > MaxSourceBytes)
        {
            throw new InvalidQuizException("Файл слишком большой.");
        }

        EnsureDecodableDimensions(source);

        using var decoded = SKBitmap.Decode(source);
        if (decoded is null)
        {
            throw new InvalidQuizException(OpenImageFailedMessage);
        }

        using var oriented = ApplyExifOrientation(decoded, source);
        using var scaled = ScaleToMaxLongEdge(oriented, MaxLongEdgePx);
        var preferPng = PreferPng(source, scaled);
        return Encode(scaled, preferPng);
    }

    private static void EnsureDecodableDimensions(byte[] source)
    {
        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            throw new InvalidQuizException(OpenImageFailedMessage);
        }

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0)
        {
            throw new InvalidQuizException(OpenImageFailedMessage);
        }

        if (info.Width > MaxSourceEdgePixels || info.Height > MaxSourceEdgePixels)
        {
            throw new InvalidQuizException(
                $"Сторона изображения не больше {MaxSourceEdgePixels} пикселей.");
        }

        // Use long arithmetic: Width*Height can overflow int near the edge cap.
        if ((long)info.Width * info.Height > MaxSourcePixels)
        {
            throw new InvalidQuizException("Изображение слишком большое (слишком много пикселей).");
        }
    }

    private static bool PreferPng(byte[] source, SKBitmap bitmap)
    {
        if (StartsWithPng(source) || StartsWithGif(source) || StartsWithBmp(source))
        {
            return true;
        }

        return HasTransparency(bitmap);
    }

    private static bool HasTransparency(SKBitmap bitmap)
    {
        if (bitmap.AlphaType is SKAlphaType.Opaque)
        {
            return false;
        }

        // Sample for non-opaque pixels; full scan is fine for classroom-sized images.
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha < 255)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static byte[] Encode(SKBitmap bitmap, bool png)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = png
            ? image.Encode(SKEncodedImageFormat.Png, 100)
            : image.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        if (data is null)
        {
            throw new InvalidQuizException(OpenImageFailedMessage);
        }

        var bytes = data.ToArray();
        if (bytes.Length <= QuizLimits.MaxImageBytes)
        {
            return bytes;
        }

        // Opaque PNG (e.g. clipboard photos) often exceeds 2 MB; fall back to JPEG.
        if (png && !HasTransparency(bitmap))
        {
            using var jpegData = image.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
            if (jpegData is null)
            {
                throw new InvalidQuizException(OpenImageFailedMessage);
            }

            bytes = jpegData.ToArray();
            if (bytes.Length <= QuizLimits.MaxImageBytes)
            {
                return bytes;
            }
        }

        throw new InvalidQuizException("Изображение больше 2 МБ.");
    }

    private static SKBitmap ScaleToMaxLongEdge(SKBitmap source, int maxLongEdge)
    {
        var longEdge = Math.Max(source.Width, source.Height);
        if (longEdge <= maxLongEdge)
        {
            return source.Copy();
        }

        var scale = (float)maxLongEdge / longEdge;
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        var info = new SKImageInfo(width, height, source.ColorType, source.AlphaType);
        var scaled = new SKBitmap(info);
        if (!source.ScalePixels(scaled, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None)))
        {
            scaled.Dispose();
            throw new InvalidQuizException(OpenImageFailedMessage);
        }

        return scaled;
    }

    private static SKBitmap ApplyExifOrientation(SKBitmap bitmap, byte[] source)
    {
        var orientation = ReadJpegExifOrientation(source);
        if (orientation is null or 1)
        {
            return bitmap.Copy();
        }

        using var working = bitmap.Copy();
        return orientation switch
        {
            2 => Flip(working, horizontal: true, vertical: false),
            3 => Rotate(working, 180),
            4 => Flip(working, horizontal: false, vertical: true),
            5 => FlipThenRotate(working, 270),
            6 => Rotate(working, 90),
            7 => FlipThenRotate(working, 90),
            8 => Rotate(working, 270),
            _ => working.Copy()
        };
    }

    private static SKBitmap FlipThenRotate(SKBitmap source, int degrees)
    {
        using var flipped = Flip(source, horizontal: true, vertical: false);
        return Rotate(flipped, degrees);
    }

    private static SKBitmap Rotate(SKBitmap source, int degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        var cos = Math.Abs(Math.Cos(radians));
        var sin = Math.Abs(Math.Sin(radians));
        var width = Math.Max(1, (int)Math.Round(source.Width * cos + source.Height * sin));
        var height = Math.Max(1, (int)Math.Round(source.Width * sin + source.Height * cos));
        var info = new SKImageInfo(width, height, source.ColorType, source.AlphaType);
        var result = new SKBitmap(info);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(width / 2f, height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0);
        return result;
    }

    private static SKBitmap Flip(SKBitmap source, bool horizontal, bool vertical)
    {
        var result = new SKBitmap(source.Width, source.Height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(horizontal ? -1 : 1, vertical ? -1 : 1, source.Width / 2f, source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0);
        return result;
    }

    private static int? ReadJpegExifOrientation(byte[] data)
    {
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
        {
            return null;
        }

        var index = 2;
        while (index + 4 < data.Length)
        {
            if (data[index] != 0xFF)
            {
                return null;
            }

            var marker = data[index + 1];
            if (marker is 0xD9 or 0xDA)
            {
                return null;
            }

            if (index + 3 >= data.Length)
            {
                return null;
            }

            var length = (data[index + 2] << 8) | data[index + 3];
            if (length < 2 || index + 2 + length > data.Length)
            {
                return null;
            }

            if (marker == 0xE1)
            {
                return ReadOrientationFromExif(data.AsSpan(index + 4, length - 2));
            }

            index += 2 + length;
        }

        return null;
    }

    private static int? ReadOrientationFromExif(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 14)
        {
            return null;
        }

        if (!(payload[0] == (byte)'E' && payload[1] == (byte)'x'
              && payload[2] == (byte)'i' && payload[3] == (byte)'f'
              && payload[4] == 0 && payload[5] == 0))
        {
            return null;
        }

        var tiff = payload[6..];
        var littleEndian = tiff[0] == (byte)'I' && tiff[1] == (byte)'I';
        if (!littleEndian && !(tiff[0] == (byte)'M' && tiff[1] == (byte)'M'))
        {
            return null;
        }

        var ifdOffset = ReadUInt32(tiff, 4, littleEndian);
        if (ifdOffset + 2 > (uint)tiff.Length)
        {
            return null;
        }

        var entryCount = ReadUInt16(tiff, (int)ifdOffset, littleEndian);
        var entryStart = (int)ifdOffset + 2;
        for (var i = 0; i < entryCount; i++)
        {
            var offset = entryStart + i * 12;
            if (offset + 12 > tiff.Length)
            {
                break;
            }

            var tag = ReadUInt16(tiff, offset, littleEndian);
            if (tag != 0x0112)
            {
                continue;
            }

            return ReadUInt16(tiff, offset + 8, littleEndian);
        }

        return null;
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset, bool littleEndian)
    {
        return littleEndian
            ? (ushort)(data[offset] | (data[offset + 1] << 8))
            : (ushort)((data[offset] << 8) | data[offset + 1]);
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset, bool littleEndian)
    {
        return littleEndian
            ? (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24))
            : (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
    }

    private static bool StartsWithPng(byte[] data) =>
        data.Length >= 8
        && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47;

    private static bool StartsWithGif(byte[] data) =>
        data.Length >= 6
        && data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F';

    private static bool StartsWithBmp(byte[] data) =>
        data.Length >= 2 && data[0] == (byte)'B' && data[1] == (byte)'M';
}
