using System.Text;

namespace StepInDev.Quiz.Domain;

internal static class UnicodeFormC
{
    public static string Normalize(string text)
    {
        StringBuilder? result = null;
        var chunkStart = 0;
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsSurrogatePair(text, i))
            {
                i += 2;
                continue;
            }

            if (!char.IsSurrogate(text[i]))
            {
                i++;
                continue;
            }

            result ??= new StringBuilder(text.Length);
            AppendNormalizedChunk(result, text, chunkStart, i);
            result.Append(text[i]);
            i++;
            chunkStart = i;
        }

        if (result is null)
        {
            return text.Normalize(NormalizationForm.FormC);
        }

        AppendNormalizedChunk(result, text, chunkStart, text.Length);
        return result.ToString();
    }

    private static void AppendNormalizedChunk(StringBuilder target, string source, int start, int end)
    {
        if (end > start)
        {
            target.Append(source.Substring(start, end - start).Normalize(NormalizationForm.FormC));
        }
    }
}
