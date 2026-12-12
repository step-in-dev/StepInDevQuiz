using System.Text.Encodings.Web;

namespace StepInDev.Quiz.Hosting.StudentHost;

internal static class ReviewPages
{
    private const string ReviewResourceName = "StepInDev.Quiz.Hosting.StudentHost.Templates.review.html";

    private static readonly string ReviewTemplate = LoadTemplate(ReviewResourceName);

    public static string Review(
        Guid quizId,
        string accessToken,
        string playerVersion,
        Guid? questionId = null,
        bool hardestFirst = false,
        Guid? runId = null)
    {
        var token = HtmlEncoder.Default.Encode(accessToken);
        var version = HtmlEncoder.Default.Encode(playerVersion);
        var question = questionId is Guid id
            ? HtmlEncoder.Default.Encode(id.ToString("D"))
            : string.Empty;
        var sort = hardestFirst ? "hardest" : string.Empty;
        var reportSrc = runId is Guid run && run != Guid.Empty
            ? $"/api/review/quizzes/{quizId:D}/runs/{run:D}"
            : $"/api/review/quizzes/{quizId:D}";

        return ReviewTemplate
            .Replace("{{QUIZ_ID}}", quizId.ToString("D"), StringComparison.Ordinal)
            .Replace("{{REPORT_SRC}}", HtmlEncoder.Default.Encode(reportSrc), StringComparison.Ordinal)
            .Replace("{{TOKEN}}", token, StringComparison.Ordinal)
            .Replace("{{QUESTION}}", question, StringComparison.Ordinal)
            .Replace("{{SORT}}", sort, StringComparison.Ordinal)
            .Replace("{{PLAYER_VERSION}}", version, StringComparison.Ordinal);
    }

    private static string LoadTemplate(string resourceName)
    {
        var assembly = typeof(ReviewPages).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded template '{resourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
