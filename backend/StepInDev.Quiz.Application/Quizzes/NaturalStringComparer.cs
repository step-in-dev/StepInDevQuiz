using System.Globalization;

namespace StepInDev.Quiz.Application.Quizzes;

/// <summary>
/// Compares text runs with the current culture (ignoring case) and ASCII digit runs by numeric value,
/// so «вариант 2» sorts before «вариант 10». Digit runs of any length are compared without parsing.
/// </summary>
public sealed class NaturalStringComparer : IComparer<string?>
{
    public static NaturalStringComparer CurrentCultureIgnoreCase { get; } = new();

    private NaturalStringComparer()
    {
    }

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var compareInfo = CultureInfo.CurrentCulture.CompareInfo;
        var i = 0;
        var j = 0;
        while (i < x.Length && j < y.Length)
        {
            var xDigit = char.IsAsciiDigit(x[i]);
            var yDigit = char.IsAsciiDigit(y[j]);
            var xEnd = RunEnd(x, i, xDigit);
            var yEnd = RunEnd(y, j, yDigit);

            int result;
            if (xDigit && yDigit)
            {
                result = CompareDigitRuns(x.AsSpan(i, xEnd - i), y.AsSpan(j, yEnd - j));
            }
            else if (xDigit != yDigit)
            {
                result = xDigit ? -1 : 1;
            }
            else
            {
                result = compareInfo.Compare(x, i, xEnd - i, y, j, yEnd - j, CompareOptions.IgnoreCase);
            }

            if (result != 0)
            {
                return result;
            }

            i = xEnd;
            j = yEnd;
        }

        return (x.Length - i).CompareTo(y.Length - j);
    }

    private static int RunEnd(string text, int start, bool digits)
    {
        var end = start;
        while (end < text.Length && char.IsAsciiDigit(text[end]) == digits)
        {
            end++;
        }

        return end;
    }

    private static int CompareDigitRuns(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        var leftTrimmed = left.TrimStart('0');
        var rightTrimmed = right.TrimStart('0');
        var lengthCmp = leftTrimmed.Length.CompareTo(rightTrimmed.Length);
        if (lengthCmp != 0)
        {
            return lengthCmp;
        }

        var valueCmp = leftTrimmed.SequenceCompareTo(rightTrimmed);
        if (valueCmp != 0)
        {
            return Math.Sign(valueCmp);
        }

        return left.Length.CompareTo(right.Length);
    }
}
