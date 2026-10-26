using System.Buffers.Binary;

namespace StepInDev.Quiz.Application.Tests.Support;

internal static class TestImages
{
    /// <summary>1×1 PNG (red pixel).</summary>
    public static byte[] TinyPng { get; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>Minimal valid JPEG (1×1) with SOF0 dimensions.</summary>
    public static byte[] TinyJpeg { get; } = Convert.FromBase64String(
        "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQH/wAALCAABAAEBAREA/9oACAEBAAA/AP/Z");

    /// <summary>PNG signature + forged IHDR dimensions (no pixel data).</summary>
    public static byte[] PngHeader(int width, int height, ReadOnlySpan<byte> chunkType = default)
    {
        var type = chunkType.IsEmpty ? "IHDR"u8 : chunkType;
        var data = new byte[24];
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        signature.CopyTo(data);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(8, 4), 13);
        type.CopyTo(data.AsSpan(12, 4));
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(16, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(20, 4), height);
        return data;
    }
}
