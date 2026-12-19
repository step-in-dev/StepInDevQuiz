namespace StepInDev.Quiz.Application.Llm;

internal static class MaterialLineCounter
{
    public static int CountLines(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Span<byte> buffer = stackalloc byte[4096];
        var newlines = 0;
        var total = 0;
        var last = (byte)0;
        int read;
        while ((read = stream.Read(buffer)) > 0)
        {
            total += read;
            last = buffer[read - 1];
            newlines += buffer[..read].Count((byte)'\n');
        }

        if (total == 0)
        {
            return 0;
        }

        return last == (byte)'\n' ? newlines : newlines + 1;
    }

    public static int CountLines(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            return CountLines(stream);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public static int CountLines(IMaterialEntry entry)
    {
        try
        {
            using var stream = entry.OpenRead();
            return CountLines(stream);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public static string FormatInlineFileLine(string path, int lineCount) =>
        $"{path} ({lineCount} lines)";
}
