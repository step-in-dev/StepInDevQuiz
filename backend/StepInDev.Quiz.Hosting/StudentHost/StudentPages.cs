using System.Text.Encodings.Web;

namespace StepInDev.Quiz.Hosting.StudentHost;

internal static class StudentPages
{
    // Must match LogicalName on the EmbeddedResource items in the Hosting csproj.
    private const string IndexResourceName = "StepInDev.Quiz.Hosting.StudentHost.Templates.index.html";
    private const string TakeResourceName = "StepInDev.Quiz.Hosting.StudentHost.Templates.take.html";
    private const string TakeCrosswordResourceName = "StepInDev.Quiz.Hosting.StudentHost.Templates.take-crossword.html";

    private static readonly string IndexTemplate = LoadTemplate(IndexResourceName);
    private static readonly string TakeTemplate = LoadTemplate(TakeResourceName);
    private static readonly string TakeCrosswordTemplate = LoadTemplate(TakeCrosswordResourceName);

    public static string Index(string assetVersion, string? error = null, string? code = null)
    {
        var errorHtml = string.IsNullOrWhiteSpace(error)
            ? string.Empty
            : $"""
              <p class="error">{HtmlEncoder.Default.Encode(error)}</p>
              """;
        var codeValue = string.IsNullOrEmpty(code)
            ? string.Empty
            : HtmlEncoder.Default.Encode(code);
        var version = HtmlEncoder.Default.Encode(assetVersion);

        return IndexTemplate
            .Replace("{{ASSET_VERSION}}", version, StringComparison.Ordinal)
            .Replace("{{ERROR}}", errorHtml, StringComparison.Ordinal)
            .Replace("{{CODE}}", codeValue, StringComparison.Ordinal);
    }

    public static string Take(string code, string playerVersion)
    {
        var encodedCode = HtmlEncoder.Default.Encode(code);
        var version = HtmlEncoder.Default.Encode(playerVersion);

        return TakeTemplate
            .Replace("{{CODE}}", encodedCode, StringComparison.Ordinal)
            .Replace("{{PLAYER_VERSION}}", version, StringComparison.Ordinal);
    }

    public static string TakeCrossword(string code, string playerVersion)
    {
        var encodedCode = HtmlEncoder.Default.Encode(code);
        var version = HtmlEncoder.Default.Encode(playerVersion);

        return TakeCrosswordTemplate
            .Replace("{{CODE}}", encodedCode, StringComparison.Ordinal)
            .Replace("{{PLAYER_VERSION}}", version, StringComparison.Ordinal);
    }

    private static string LoadTemplate(string resourceName)
    {
        var assembly = typeof(StudentPages).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded template '{resourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
