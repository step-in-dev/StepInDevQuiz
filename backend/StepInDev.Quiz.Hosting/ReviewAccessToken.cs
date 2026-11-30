using System.Security.Cryptography;
using System.Text;

namespace StepInDev.Quiz.Hosting;

internal sealed class ReviewAccessToken
{
    public const string HeaderName = "X-Review-Token";
    public const string QueryName = "token";

    public ReviewAccessToken(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    public string Value { get; }

    public bool Equals(string? actual)
    {
        if (actual is null)
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(Value);
        var actualBytes = Encoding.UTF8.GetBytes(actual);
        if (expectedBytes.Length != actualBytes.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }
}
