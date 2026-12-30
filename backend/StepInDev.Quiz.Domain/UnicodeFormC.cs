using System.Text;

namespace StepInDev.Quiz.Domain;

internal static class UnicodeFormC
{
    public static string Normalize(string text)
    {
        if (!HasUnpairedSurrogate(text))
        {
            return text.Normalize(NormalizationForm.FormC);
        }

        var result = new StringBuilder(text.Length);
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

            AppendNormalizedChunk(result, text, chunkStart, i);
            result.Append(text[i]);
            i++;
            chunkStart = i;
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

    private static bool HasUnpairedSurrogate(string text)
    {
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsSurrogatePair(text, i))
            {
                i += 2;
                continue;
            }

            if (char.IsSurrogate(text[i]))
            {
                return true;
            }

            i++;
        }

        return false;
    }
}
