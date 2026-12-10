using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace StepInDev.Quiz.Hosting;

public static class MdnsHostName
{
    public static bool TryGetLocalUrlHost([NotNullWhen(true)] out string? host)
    {
        host = null;

        string raw;
        try
        {
            raw = Dns.GetHostName();
        }
        catch (Exception)
        {
            return false;
        }

        return TryFormatFromHostName(raw, out host);
    }

    public static bool TryFormatFromHostName(string? hostName, [NotNullWhen(true)] out string? host)
    {
        host = null;

        if (string.IsNullOrWhiteSpace(hostName))
        {
            return false;
        }

        var firstDot = hostName.IndexOf('.');
        var label = firstDot < 0 ? hostName : hostName[..firstDot];
        label = label.ToLowerInvariant();

        if (!IsValidDnsLabel(label))
        {
            return false;
        }

        host = $"{label}.local";
        return true;
    }

    private static bool IsValidDnsLabel(string label)
    {
        if (label.Length is < 1 or > 63)
        {
            return false;
        }

        if (label[0] == '-' || label[^1] == '-')
        {
            return false;
        }

        foreach (var c in label)
        {
            if (char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
            {
                continue;
            }

            return false;
        }

        return true;
    }
}
