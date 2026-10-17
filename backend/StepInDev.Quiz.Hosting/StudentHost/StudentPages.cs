using System.Text.Encodings.Web;
using StepInDev.Quiz.Application.Quizzes;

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
        var jsCode = JavaScriptStringEncode(code);
        var version = HtmlEncoder.Default.Encode(playerVersion);
        var fullNameMaxLength = QuizAttemptLimits.FullNameMaxLength;
        return $$"""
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
                  html, body {
                    margin: 0;
                    min-height: 100%;
                    background: #f7f4ee;
                  }
                  html { height: 100%; }
                  body { min-height: 100vh; }
                  .gate {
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
                  }
                  .gate .card {
                    width: min(28rem, 100%);
                    padding: 2rem 1.75rem 1.75rem;
                    border-radius: 0.45rem;
                    background: var(--card);
                    box-shadow:
                      0 1px 2px rgba(18, 40, 60, 0.04),
                      0 18px 50px rgba(18, 40, 60, 0.14);
                  }
                  .gate h1 {
                    margin: 0 0 0.5rem;
                    font-size: 1.65rem;
                    font-weight: 700;
                    letter-spacing: -0.02em;
                    text-align: center;
                  }
                  .gate .hint {
                    margin: 0 0 1.35rem;
                    color: var(--muted);
                    font-size: 0.98rem;
                    line-height: 1.45;
                    text-align: center;
                  }
                  .gate .error {
                    margin: 0 0 1rem;
                    color: var(--error);
                    font-size: 0.95rem;
                    text-align: center;
                  }
                  .gate .status {
                    margin: 0;
                    color: var(--muted);
                    font-size: 0.98rem;
                    text-align: center;
                  }
                  .gate label {
                    display: block;
                    margin-bottom: 0.4rem;
                    font-weight: 600;
                    font-size: 0.95rem;
                  }
                  .gate input[type="text"] {
                    width: 100%;
                    font-size: 1.1rem;
                    letter-spacing: normal;
                    text-transform: none;
                    padding: 0.7rem 0.85rem;
                    border: 1px solid var(--line);
                    border-radius: 0.35rem;
                    background: #fff;
                    color: var(--ink);
                    outline: none;
                  }
                  .gate input[type="text"]:focus {
                    border-color: var(--accent);
                    box-shadow: 0 0 0 3px rgba(43, 108, 176, 0.18);
                  }
                  .gate button {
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
                  }
                  .gate button:hover { background: var(--accent-hover); }
                  .gate button:disabled {
                    opacity: 0.65;
                    cursor: default;
                  }
                </style>
              </head>
              <body>
                <div id="root"></div>
                <script src="/player.iife.js?v={{version}}"></script>
                <script>
                  (function () {
                    var code = "{{jsCode}}";
                    var root = document.getElementById("root");
                    var attemptKey = "stepindev.attempt:" + code;

                    function storageGet(key) {
                      try { return sessionStorage.getItem(key); } catch (e) { return null; }
                    }

                    function storageSet(key, value) {
                      try { sessionStorage.setItem(key, value); } catch (e) { }
                    }

                    function showMessage(text, isError) {
                      root.innerHTML = "";
                      var gate = document.createElement("main");
                      gate.className = "gate";
                      var card = document.createElement("div");
                      card.className = "card";
                      var title = document.createElement("h1");
                      title.textContent = "StepInDev Quiz";
                      var status = document.createElement("p");
                      status.className = isError ? "error" : "status";
                      status.textContent = text;
                      card.appendChild(title);
                      card.appendChild(status);
                      gate.appendChild(card);
                      root.appendChild(gate);
                    }

                    function mountPlayer(attemptId) {
                      root.innerHTML = "";
                      var player = document.createElement("stepindev-player");
                      player.setAttribute("src", "/api/quizzes/" + encodeURIComponent(code));
                      if (attemptId) {
                        player.setAttribute("attempt-id", attemptId);
                      }
                      root.appendChild(player);
                    }

                    function showNameForm(errorText) {
                      root.innerHTML = "";
                      var gate = document.createElement("main");
                      gate.className = "gate";
                      var card = document.createElement("div");
                      card.className = "card";
                      var title = document.createElement("h1");
                      title.textContent = "StepInDev Quiz";
                      var hint = document.createElement("p");
                      hint.className = "hint";
                      hint.textContent = "Перед тестом укажите свои данные.";
                      var form = document.createElement("form");
                      var label = document.createElement("label");
                      label.htmlFor = "fullName";
                      label.textContent = "Фамилия и имя";
                      var input = document.createElement("input");
                      input.id = "fullName";
                      input.name = "fullName";
                      input.type = "text";
                      input.required = true;
                      input.maxLength = {{fullNameMaxLength}};
                      input.autocomplete = "name";
                      input.autofocus = true;
                      var button = document.createElement("button");
                      button.type = "submit";
                      button.textContent = "Начать";
                      form.appendChild(label);
                      form.appendChild(input);
                      form.appendChild(button);
                      card.appendChild(title);
                      card.appendChild(hint);
                      if (errorText) {
                        var error = document.createElement("p");
                        error.className = "error";
                        error.textContent = errorText;
                        card.appendChild(error);
                      }
                      card.appendChild(form);
                      gate.appendChild(card);
                      root.appendChild(gate);

                      form.addEventListener("submit", function (event) {
                        event.preventDefault();
                        var fullName = (input.value || "").trim();
                        if (!fullName) {
                          showNameForm("Укажите ФИО.");
                          return;
                        }

                        button.disabled = true;
                        fetch("/api/quizzes/" + encodeURIComponent(code) + "/attempts", {
                          method: "POST",
                          credentials: "same-origin",
                          headers: {
                            Accept: "application/json",
                            "Content-Type": "application/json"
                          },
                          body: JSON.stringify({ fullName: fullName })
                        })
                          .then(function (response) {
                            return response.json().then(function (body) {
                              return { ok: response.ok, status: response.status, body: body };
                            });
                          })
                          .then(function (result) {
                            if (!result.ok) {
                              var message =
                                result.body && result.body.error
                                  ? result.body.error
                                  : "Не удалось начать попытку (" + result.status + ").";
                              showNameForm(message);
                              return;
                            }

                            var attemptId = result.body.attemptId;
                            if (!attemptId) {
                              showNameForm("Не удалось начать попытку.");
                              return;
                            }

                            storageSet(attemptKey, attemptId);
                            mountPlayer(attemptId);
                          })
                          .catch(function () {
                            showNameForm("Не удалось начать попытку.");
                          });
                      });
                    }

                    function startWithAttempt(attemptId) {
                      fetch(
                        "/api/quizzes/" +
                          encodeURIComponent(code) +
                          "?attemptId=" +
                          encodeURIComponent(attemptId),
                        {
                          credentials: "same-origin",
                          headers: { Accept: "application/json" }
                        }
                      )
                        .then(function (response) {
                          if (response.status === 409) {
                            showMessage("Вы уже отправили ответы по этой попытке.", false);
                            return null;
                          }

                          if (response.ok) {
                            mountPlayer(attemptId);
                            return null;
                          }

                          return response.json().then(
                            function (body) {
                              return { status: response.status, body: body || {} };
                            },
                            function () {
                              return { status: response.status, body: {} };
                            }
                          );
                        })
                        .then(function (failure) {
                          if (!failure) {
                            return;
                          }

                          // QuizNotReadyException returns { error, issues }; keep the attempt.
                          if (Array.isArray(failure.body.issues)) {
                            var notReady =
                              failure.body.error ||
                              "Тест не готов к прохождению.";
                            showMessage(notReady, true);
                            return;
                          }

                          if (failure.status === 404) {
                            showMessage(
                              failure.body.error || "Тест не найден.",
                              true
                            );
                            return;
                          }

                          // Invalid/unknown attempt — ask for ФИО again.
                          try { sessionStorage.removeItem(attemptKey); } catch (e) { }
                          showNameForm(
                            failure.body.error ||
                              "Не удалось продолжить попытку. Укажите ФИО снова."
                          );
                        })
                        .catch(function () {
                          showMessage("Не удалось открыть тест.", true);
                        });
                    }

                    showMessage("Загрузка…", false);
                    fetch("/api/quizzes/" + encodeURIComponent(code) + "/taking", {
                      credentials: "same-origin",
                      headers: { Accept: "application/json" }
                    })
                      .then(function (response) {
                        if (!response.ok) {
                          throw new Error("taking");
                        }
                        return response.json();
                      })
                      .then(function (taking) {
                        if (!taking || !taking.collectStudentInfo) {
                          mountPlayer(null);
                          return;
                        }

                        var existing = storageGet(attemptKey);
                        if (existing) {
                          startWithAttempt(existing);
                          return;
                        }

                        showNameForm(null);
                      })
                      .catch(function () {
                        showMessage("Не удалось открыть тест.", true);
                      });
                  })();
                </script>
              </body>
            </html>
            """;
    }

    private static string JavaScriptStringEncode(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("</", "<\\/", StringComparison.Ordinal);
    }
}
