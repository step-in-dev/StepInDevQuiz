using System.Text.Encodings.Web;

namespace StepInDev.Quiz.Hosting.StudentHost;

internal static class StudentPages
{
    public static string Index(string? error = null)
    {
        var errorHtml = string.IsNullOrWhiteSpace(error)
            ? string.Empty
            : $"""
              <p class="error">{HtmlEncoder.Default.Encode(error)}</p>
              """;

        return
            $$"""
            <!doctype html>
            <html lang="ru">
              <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>StepInDev Quiz</title>
                <style>
                  body { font-family: system-ui, sans-serif; max-width: 28rem; margin: 1.5rem auto; padding: 0 1rem; color: #12202b; }
                  h1 { font-size: 1.5rem; }
                  label { display: block; margin-bottom: 0.35rem; font-weight: 600; }
                  input[type="text"] {
                    width: 100%;
                    box-sizing: border-box;
                    font-size: 1.25rem;
                    letter-spacing: 0.12em;
                    text-transform: uppercase;
                    padding: 0.6rem 0.75rem;
                    border: 1px solid #9aabba;
                    border-radius: 8px;
                  }
                  button {
                    margin-top: 0.75rem;
                    padding: 0.55rem 1rem;
                    font-size: 1rem;
                    border: 0;
                    border-radius: 8px;
                    background: #185fa5;
                    color: #fff;
                    cursor: pointer;
                  }
                  .error { color: #c62828; }
                  .hint { color: #5a6b7a; font-size: 0.95rem; }
                </style>
              </head>
              <body>
                <h1>StepInDev Quiz</h1>
                <p class="hint">Введите код теста, который дал учитель.</p>
                {{errorHtml}}
                <form method="post" action="/join">
                  <label for="code">Код теста</label>
                  <input id="code" name="code" type="text" autocomplete="off" autocapitalize="characters" spellcheck="false" required maxlength="6" />
                  <button type="submit">Открыть</button>
                </form>
              </body>
            </html>
            """;
    }

    public static string Take(string code, string playerVersion)
    {
        var safeCode = HtmlEncoder.Default.Encode(code);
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
                <stepindev-player src="/api/quizzes/{{safeCode}}"></stepindev-player>
                <script src="/player.iife.js?v={{version}}"></script>
              </body>
            </html>
            """;
    }
}
