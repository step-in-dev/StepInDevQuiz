using System.Text;
using System.Text.Encodings.Web;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Hosting.StudentHost;

internal static class StudentPages
{
    public static string Index(IReadOnlyList<QuizSummary> quizzes)
    {
        var body = new StringBuilder();
        if (quizzes.Count == 0)
        {
            body.Append("<p>Тестов пока нет.</p>");
        }
        else
        {
            body.Append("<ul>");
            foreach (var quiz in quizzes)
            {
                var title = string.IsNullOrWhiteSpace(quiz.Title) ? QuizTakingService.UntitledTitle : quiz.Title;
                body.Append("<li><a href=\"/take/")
                    .Append(quiz.Id)
                    .Append("\">")
                    .Append(HtmlEncoder.Default.Encode(title))
                    .Append("</a></li>");
            }

            body.Append("</ul>");
        }

        return
            """
            <!doctype html>
            <html lang="ru">
              <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>StepInDev Quiz</title>
                <style>
                  body { font-family: system-ui, sans-serif; max-width: 44rem; margin: 1.5rem auto; padding: 0 1rem; color: #12202b; }
                  h1 { font-size: 1.5rem; }
                  a { color: #185fa5; }
                </style>
              </head>
              <body>
                <h1>StepInDev Quiz</h1>
            """
            + body
            + """
              </body>
            </html>
            """;
    }

    public static string Take(Guid id, string playerVersion)
    {
        var version = HtmlEncoder.Default.Encode(playerVersion);
        return $$"""
            <!doctype html>
            <html lang="ru">
              <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>StepInDev Quiz</title>
                <style>
                  html, body {
                    margin: 0;
                    min-height: 100vh;
                    background: #f3f6f9;
                  }
                </style>
              </head>
              <body>
                <stepindev-player src="/api/quizzes/{{id}}"></stepindev-player>
                <script src="/player.iife.js?v={{version}}"></script>
              </body>
            </html>
            """;
    }
}
