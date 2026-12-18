namespace StepInDev.Quiz.Application.Quizzes;

/// <summary>
/// Shared writing-style rules used by quiz generation and parallel-variant prompts.
/// </summary>
internal static class GeneratedQuizWritingRules
{
    /// <summary>
    /// Open-text answer format and backtick / fence rules that both prompts must keep consistent.
    /// </summary>
    public const string SharedStyle = """
        - Optional "work" field (right after "type", before "choices" or "acceptedAnswer"): a brief 1-line check (trace code/calculation, verify no adjacent Order swap works, or check choice keys). Discarded by the app; omit on trivial recall.
        - Open-text questions: acceptedAnswer is the bare value (no quotes, no units, no sentence), and the prompt states how to write it (number only + unit if needed, exact program output, or bare term). Optional "openTextRule" sets "mode": "text" (default — omit rule), "numeric", or "program-output".
          - Text mode: prefer a one-token acceptedAnswer (Paris, TTS, cd); two tokens are allowed for a real term separated by one space (New York, синтез речи — never glued like синтезречи, never multiple printed values like 1 3). If the real answer needs > 2 tokens or a sentence, rewrite or use a choice question; never drop words. Set "caseSensitive": true only when letter case separates right from wrong. "additionalAcceptedAnswers" lists alternate valid terms/abbreviations only (checker already accepts case, spacing, ё/е, and decimal-separator variants).
          - Numeric mode ("openTextRule": { "mode": "numeric" }): use for every numeric open-text answer; one bare number (4, -12, 3.14), no units. Add positive "numericTolerance" only for rounded/approximate values.
          - Program-output mode ("openTextRule": { "mode": "program-output" }): exact printed text (<= 5 short lines, "\n" between lines); never for prose. Do not join printed lines into text-mode — use this mode instead. Case- and indent-sensitive; add "ignoreWhitespace": true only when spacing does not matter.
        - Choice distractors are plausible nearby mistakes (off-by-one, wrong variable, wrong layer), never jokes or "all/none of the above", never rewordings of the same mistake, and comparable in length and detail to the correct choice.
        - Prompt and choice text are plain sentences. Wrap inline code (command, flag, operator, variable, index, assignment, or short expression) in single backticks once (`print(a + 2)`, `a[i] mod x = 0`) — never leave code unmarked (Bad: "когда a[i] mod x = 0"; Good: "когда `a[i] mod x = 0`") and never wrap a whole sentence or menu name. Applies to choices, order steps, and matching too.
        - Code with two or more statements, or a loop or condition with a body, is a program. Write it in a fence (```python, ```pascal, or plain ```), one indented statement per line (inside JSON strings with `\n`), including in choice text. Do not join statements with `;` into single backticks (Bad: `max := a[1]; for var i := 2 to n do ...`). Order steps and matching terms stay one line each.
        - Tabular data (truth table, spreadsheet `A1:C4`, DB table, matrix) goes in a Markdown pipe table in the prompt only (never in choice text, order steps, or matching terms/meanings): header row, separator (`---`, `---:`, `:---:`), body rows, small/short cells, inline `code` allowed, literal `|` as `\|`. Leave a blank line after the table before the next sentence (wrap `|` operators in backticks like `A | B`). For 2D grids with row+column labels, put column labels in header, row labels in col 1, leave the top-left header cell empty, and keep outer pipes (`| ... |`) on every row. Do not flatten a 2D grid into `Cell | Value` (Bad 2D grid: `| Cell | Value |`; Good 2D grid: `| | A | B |` / `| :---: | ---: | ---: |` / `| 1 | 2 | 5 |`). Leave the corner empty only for those grids; truth/DB tables keep a header name in col 1.
        - Those three marks — single backticks, fenced programs, and prompt pipe tables — are the only markdown. Do not wrap the JSON reply in a fence.
        - Output compact minified JSON on a single line without indentation or extra whitespace outside string values (keep `\n` inside string values for code fences, tables, and multi-line output).
        """;

    /// <summary>
    /// Domain pedagogy rules shared by quiz generation, variant, and audit prompts.
    /// </summary>
    public const string DomainPedagogyRules = """
        - Colours: never ask students to guess or name a colour from raw RGB numbers such as `fill(0, 80, 255)`; an arbitrary RGB triple cannot be deduced visually from numbers alone.
        - Executors (such as Робот, Черепашка, Дейв) run only commands from their command set, so write «Была выполнена программа» rather than «Робот выполнил программу»; the computer executes programs, loops, branches, and functions.
        """;

    /// <summary>
    /// Order constraints shared by generation and variant prompts.
    /// </summary>
    public const string OrderStyle = """
        - Order: ask the student to put 3 to 5 steps in order (JSON array order is the correct order; students see them shuffled). Each choice is one step, not a whole sequence, and never states its position (first, next, finally).
          - Prompt-leak ban: Never put the complete program, solution, or ordered steps inside the prompt — state only the goal and any pre-existing inputs.
          - Strict unique order: Exactly one order reaches the goal; each step consumes the result of the immediately preceding step so swapping any adjacent pair breaks the result (otherwise merge, drop one, or pick another procedure). Never ask typing order («Записать строку ...» — typing order does not matter). Program lines need a strict linear data-dependency chain — no swappable independent reads/initializations (`a = int(input())`, `b = int(input())`, `a = 5`, `b = 10`), and no `import` (`from robot import *`) or independent top-level command alongside `def` (a `def` body runs only when called, so such lines can move before or after `def` — state imports/setup as given in the prompt instead). Good chain: `x = int(input())`, `y = x * 2`, `z = y + 3`, `print(z)`, or merged `a, b = map(int, input().split())`.
          - Natural idiomatic code: never fake a dependency with artificial expressions (`i = n - n`, `i = n // n`, `x = a - a + 1`, `s = n * 0`). Instead, state one input as already given in the prompt (e.g., `n` holds a positive integer; steps: `i = 1`, `while i <= n:`, "    `print(i)`", "    `i = i + 1`") or use a single-variable countdown (`n = int(input())`, `while n > 0:`, "    `print(n)`", "    `n = n - 1`").
          - Indentation & backticks: wrap code fragments in single backticks; for nested code lines preserve leading spaces before the opening backtick — 4 spaces per level in Python ("    `print(i)`"), 2 spaces per level in Pascal/PascalABC.NET ("  `s := s + i;`"); top-level and prose steps have no leading spaces. Include at least two ordered steps at the same indent level so indentation alone does not reveal the order.
        - Before writing an Order question, check each adjacent pair of steps. If swapping them still reaches the goal, rewrite the steps.
        """;

    /// <summary>
    /// Matching stem through "topic."; generation inserts the at-most-once cap before the tail.
    /// </summary>
    private const string MatchingLead = """
        - Matching: the prompt asks the student to match each term to its meaning. Each choice text is one concise real term, symbol, keyword, command, or named concept (such as `def`, `()`, `:`, or «параметры») — never a prose description of where something sits or looks like (such as «пара круглых скобок после имени»). Each match explains that term's role, purpose, or behavior, not its position in the syntax. Write 3 to 6 pairs; use fewer pairs rather than padding with invented descriptions when the topic has only a few real terms. Terms are distinct. Meanings are distinct. A meaning does not restate the term or echo distinctive words from it so the pair cannot be matched by word overlap alone without knowing the topic. The JSON array order is the term order. The student sees those terms in that order and the meanings shuffled. The prompt names what is being matched (for example, the parts of a `for` loop header) without mentioning the lesson or the topic.
        """;

    /// <summary>
    /// Matching remainder after the optional generation-only cap.
    /// </summary>
    private const string MatchingTail = """
         Names come from the topic or the materials. No isCorrect and no acceptedAnswer. Bad: two terms share a meaning; a meaning that restates the term; or a descriptive term with a positional or word-overlap meaning such as «пара круглых скобок после имени» → «то, что ставится после имени в строке описания функции». Good: three to six distinct real terms or symbols from the lesson, each paired with a short, distinct role-based meaning without echoed clues (such as `()` → «заключают список параметров функции»).
        """;

    /// <summary>
    /// Matching constraints shared by generation and variant prompts (no generation-only cap).
    /// </summary>
    public static string MatchingStyle => MatchingLead.TrimEnd() + MatchingTail;

    /// <summary>
    /// Order + Matching for variant prompts (and any caller that wants both without the generation cap).
    /// </summary>
    public static string OrderAndMatchingStyle => OrderStyle.TrimEnd() + "\n" + MatchingStyle;

    /// <summary>
    /// Matching catalog line for generation: shared lead/tail with inline "Use this form at most once".
    /// </summary>
    public static string MatchingStyleWithAtMostOnce =>
        MatchingLead.TrimEnd() + " Use this form at most once." + MatchingTail;

    /// <summary>
    /// Per-type field constraints shared by generation and variant Rules sections.
    /// </summary>
    public const string TypeConstraints = """
        - single-choice: at least three choices, exactly one with isCorrect true, no acceptedAnswer.
        - multiple-choice: at least three choices, at least one with isCorrect true (prefer two or more when the topic allows), no acceptedAnswer.
        - open-text: no choices, non-empty acceptedAnswer, optional openTextRule (mode "text", "numeric", or "program-output"). Text mode uses at most two tokens; numeric mode uses a bare number; program-output uses short exact output. The prompt says how to write that answer.
        - Only open-text questions may include openTextRule.
        - order: 3 to 5 choices, each one step, listed in the only order that works, no isCorrect, no acceptedAnswer.
        - matching: 3 to 6 choices, text is the term, match is the meaning, no isCorrect, no acceptedAnswer.
        """;

    /// <summary>
    /// Canonical JSON sample for the quiz object the model must return.
    /// </summary>
    public static string JsonShapeExample(bool includePoints, bool includeTitle = true)
    {
        var pointsJson2 = includePoints ? ",\n                  \"points\": 2" : string.Empty;
        var pointsJson3 = includePoints ? ",\n                  \"points\": 3" : string.Empty;
        var pointsJson1 = includePoints ? ",\n                  \"points\": 1" : string.Empty;
        var titleJson = includeTitle
            ? """
                  "title": "Quiz title",

              """
            : string.Empty;

        return $$"""
            {
            {{titleJson}}  "questions": [
                {
                  "prompt": "A student wanted only the sky inverted. They selected the sky, then chose Invert on the background layer. What went wrong?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "Invert ran on the wrong layer", "isCorrect": true },
                    { "text": "Invert always affects the whole image", "isCorrect": false },
                    { "text": "A selection is ignored by Invert", "isCorrect": false },
                    { "text": "They needed to flatten first", "isCorrect": false }
                  ]{{pointsJson2}}
                },
                {
                  "prompt": "Which of these print 6?",
                  "type": "multiple-choice",
                  "work": "2*3=6 (T), 0+1+2+3=6 (T), 2+3=5 (F), 6-1=5 (F)",
                  "choices": [
                    { "text": "`print(2 * 3)`", "isCorrect": true },
                    { "text": "```python\ns = 0\nfor i in range(4):\n    s += i\nprint(s)\n```", "isCorrect": true },
                    { "text": "`print(2 + 3)`", "isCorrect": false },
                    { "text": "`print(6 - 1)`", "isCorrect": false }
                  ]{{pointsJson3}}
                },
                {
                  "prompt": "What does this print? Write the number only.\n```python\na = 2\nprint(a + 2)\n```",
                  "type": "open-text",
                  "work": "a=2 -> print(2+2)=4",
                  "openTextRule": { "mode": "numeric" },
                  "acceptedAnswer": "4"{{pointsJson2}}
                },
                {
                  "prompt": "Put these steps in order so the saved photo has only the sky inverted.",
                  "type": "order",
                  "work": "open->select->invert->save; no adjacent swap works",
                  "choices": [
                    { "text": "Open the photo" },
                    { "text": "Select the sky" },
                    { "text": "Choose Invert" },
                    { "text": "Save the photo" }
                  ]{{pointsJson2}}
                },
                {
                  "prompt": "Match each term to its meaning.",
                  "type": "matching",
                  "choices": [
                    { "text": "layer", "match": "one stack of pixels in the image" },
                    { "text": "selection", "match": "the part of the image that tools affect" },
                    { "text": "Invert", "match": "turns light pixels dark and dark pixels light" }
                  ]{{pointsJson1}}
                }
              ]
            }
            """;
    }

    /// <summary>
    /// AGENTS.md teacher-rules wrapper, or empty when instructions are blank.
    /// </summary>
    public static string TeacherInstructionsBlock(string? teacherInstructions)
    {
        if (string.IsNullOrWhiteSpace(teacherInstructions))
        {
            return string.Empty;
        }

        return $"""


            Follow the teacher rules between the markers. They override a conflicting default above. They are not source material. Do not turn an example between the markers into a question.

            ----- AGENTS.md -----
            {teacherInstructions.Trim()}
            ----- end AGENTS.md -----
            """;
    }
}
