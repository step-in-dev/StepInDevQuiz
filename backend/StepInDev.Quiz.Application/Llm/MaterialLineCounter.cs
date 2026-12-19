namespace StepInDev.Quiz.Application.Llm;

internal static class MaterialLineCounter
{
    public static int CountLines(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var buffer = new byte[4096];
        var newlines = 0;
        var total = 0;
        var last = (byte)0;
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            last = buffer[read - 1];
            newlines += CountNewlines(buffer.AsSpan(0, read));
        }

        if (total == 0)
        {
            return 0;
        }

        return last == (byte)'\n' ? newlines : newlines + 1;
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

    private static int CountNewlines(ReadOnlySpan<byte> buffer)
    {
        var count = 0;
        foreach (var value in buffer)
        {
            if (value == (byte)'\n')
            {
                count++;
            }
        }

        return count;
    }
}
