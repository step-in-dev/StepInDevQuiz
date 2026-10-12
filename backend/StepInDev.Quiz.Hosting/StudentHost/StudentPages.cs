using System.Text.Encodings.Web;

namespace StepInDev.Quiz.Hosting.StudentHost;

internal static class StudentPages
{
    public static string Index(string? error = null, string? code = null)
    {
        var errorHtml = string.IsNullOrWhiteSpace(error)
            ? string.Empty
            : $"""
              <p class="error">{HtmlEncoder.Default.Encode(error)}</p>
              """;
        var codeValue = string.IsNullOrEmpty(code)
            ? string.Empty
            : HtmlEncoder.Default.Encode(code);

        return
            $$"""
            <!doctype html>
            <html lang="ru">
              <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>StepInDev Quiz</title>
                <style>
                  :root {
                    --ink: #12202b;
                    --muted: #5a6b7a;
                    --line: #c5d0da;
                    --accent: #2b6cb0;
                    --accent-hover: #245a96;
                    --error: #c62828;
                    --card: #ffffff;
                  }
                  * { box-sizing: border-box; }
                  html, body { height: 100%; }
                  body {
                    margin: 0;
                    min-height: 100vh;
                    display: grid;
                    justify-items: center;
                    align-content: start;
                    padding: clamp(2.5rem, 12vh, 6rem) 1.25rem 1.25rem;
                    color: var(--ink);
                    font-family: system-ui, -apple-system, "Segoe UI", sans-serif;
                    background-color: #c5d8cf;
                    background-image:
                      radial-gradient(rgba(255, 255, 255, 0.55) 1.1px, transparent 1.1px),
                      linear-gradient(135deg, #c8dcc8 0%, #b7d4e8 55%, #a9cce3 100%);
                    background-size: 18px 18px, auto;
                    background-position: 0 0, 0 0;
                  }
                  .card {
                    width: min(28rem, 100%);
                    padding: 2rem 1.75rem 1.75rem;
                    border-radius: 0.45rem;
                    background: var(--card);
                    box-shadow:
                      0 1px 2px rgba(18, 40, 60, 0.04),
                      0 18px 50px rgba(18, 40, 60, 0.14);
                  }
                  h1 {
                    margin: 0 0 0.5rem;
                    font-size: 1.65rem;
                    font-weight: 700;
                    letter-spacing: -0.02em;
                    text-align: center;
                  }
                  .hint {
                    margin: 0 0 1.35rem;
                    color: var(--muted);
                    font-size: 0.98rem;
                    line-height: 1.45;
                    text-align: center;
                  }
                  .error {
                    margin: -0.5rem 0 1rem;
                    color: var(--error);
                    font-size: 0.95rem;
                    text-align: center;
                  }
                  label {
                    display: block;
                    margin-bottom: 0.4rem;
                    font-weight: 600;
                    font-size: 0.95rem;
                  }
                  input[type="text"] {
                    width: 100%;
                    font-size: 1.25rem;
                    letter-spacing: 0.12em;
                    text-transform: uppercase;
                    padding: 0.7rem 0.85rem;
                    border: 1px solid var(--line);
                    border-radius: 0.35rem;
                    background: #fff;
                    color: var(--ink);
                    outline: none;
                    transition: border-color 0.15s ease, box-shadow 0.15s ease;
                  }
                  input[type="text"]:focus {
                    border-color: var(--accent);
                    box-shadow: 0 0 0 3px rgba(43, 108, 176, 0.18);
                  }
                  button {
                    display: block;
                    width: fit-content;
                    margin: 0.9rem 0 0 auto;
                    padding: 0.65rem 1.2rem;
                    font-size: 1rem;
                    font-weight: 600;
                    border: 0;
                    border-radius: 0.35rem;
                    background: var(--accent);
                    color: #fff;
                    cursor: pointer;
                    transition: background-color 0.15s ease;
                  }
                  button:hover { background: var(--accent-hover); }
                  button:focus-visible {
                    outline: 3px solid rgba(43, 108, 176, 0.35);
                    outline-offset: 2px;
                  }
                </style>
              </head>
              <body>
                <main class="card">
                  <h1>StepInDev Quiz</h1>
                  <p class="hint">Введите код теста, который дал учитель.</p>
                  {{errorHtml}}
                  <form method="post" action="/join">
                    <label for="code">Код теста</label>
                    <input id="code" name="code" type="text" value="{{codeValue}}" autocomplete="off" autocapitalize="characters" spellcheck="false" required maxlength="6" autofocus />
                    <button type="submit">Открыть</button>
                  </form>
                </main>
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
                    min-height: 100%;
                    background: #f7f4ee;
                  }
                  html {
                    height: 100%;
                  }
                  body {
                    min-height: 100vh;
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
