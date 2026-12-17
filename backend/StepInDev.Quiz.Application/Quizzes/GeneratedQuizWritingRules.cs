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
        - Open-text questions may carry an optional "openTextRule" object that says how the answer is checked. Its "mode" is "text", "numeric", or "program-output". Omit openTextRule for a plain text answer with default checking.
        - Text mode (the default): prefer a one-token acceptedAnswer (Paris, TTS, cd). Two tokens are allowed when that is the real term (синтез речи, New York). Do not glue words together (синтезречи is wrong). A two-token answer is a name or a fixed term, not several values from program output (not 1 3). If the true answer needs more than two tokens, rewrite the question or use a choice question. Do not drop words from a longer answer. Add "caseSensitive": true only when letter case separates right from wrong (True vs true). "additionalAcceptedAnswers" lists other forms that are also correct, such as an abbreviation or an alternate term; never list case, spacing, ё/е, or decimal-separator variants, because the checker already accepts them.
        - Numeric mode ("openTextRule": { "mode": "numeric" }): acceptedAnswer is one bare number (4, -12, 3.14) with no units; the prompt names the unit when one is needed («в байтах»). The checker accepts 3,14 for 3.14 and 4.0 for 4. Add a positive "numericTolerance" (such as 0.01) only when the answer is rounded or approximate; omit it for exact values. Use numeric mode for every open-text answer that is a number.
        - Program-output mode ("openTextRule": { "mode": "program-output" }): acceptedAnswer is the exact text a short program prints, with a newline character between printed lines ("1\n2\n3") or spaces between values on one line (1 2 3). Keep it to at most 5 short lines. Checking is case-sensitive and keeps indentation; add "ignoreWhitespace": true only when spaces and indentation do not matter. Never use program-output for prose or explanations.
        - Open-text answers are the bare value (42, Hello, 0): no quotes, no units, no sentence. The prompt says how to write it, in the same wording as the question: a number only (and its unit if any), the exact program output, or the bare term; two text tokens mean one line with a single space between them (New York, not NewYork and not a quoted "New York"). Do not join printed lines into one text-mode acceptedAnswer; use program-output mode for printed lines. If the result needs a sentence, use a choice question. Wrong choices are nearby mistakes (off by one, the other variable, the tool applied to the wrong layer).
        - Prompt and choice text are plain sentences; code inside them is marked as below. Any question that references tabular data — a truth table, a spreadsheet fragment (`A1:C4`), a database table, or an adjacency/weight matrix — puts that data in a Markdown pipe table in the prompt rather than listing the values in prose or in a fence. Never put a table in choice text, order steps, or matching terms/meanings.
        - A command, flag, operator, variable, index, assignment, or short expression is wrapped in single backticks, as in `print(a + 2)`, `a[i]`, `k := 0`, and `a[i] mod x = 0`. Wrap the whole fragment once, not each token. The same applies to choice text, order steps, matching terms, and matching meanings. One statement or expression only; a program goes in a fence.
        - Do not leave those fragments unmarked. Bad: "увеличивать счётчик, когда a[i] mod x = 0". Good: "увеличивать счётчик, когда `a[i] mod x = 0`".
        - Do not wrap a whole sentence or a menu name.
        - Code with two or more statements, or a loop or condition with a body, is a program. Write it in a fence, one statement per line, with the body indented. Open a Python program with ```python and a Pascal or PascalABC.NET program with ```pascal; for other languages or pseudocode use a line that is only ```. Then the lines of the program, then a line that is only ```. Those lines sit inside the JSON string with newline characters. This applies to choice text too. Do not join statements with `;` on one line to fit single backticks. Order steps and matching terms stay one line each.
          Bad choice: `max := a[1]; for var i := 2 to n do if a[i] > max then max := a[i];`
          Good choice:
          ```pascal
          max := a[1];
          for var i := 2 to n do
            if a[i] > max then
              max := a[i];
          ```
        - A pipe table in the prompt has a header row, a separator row (`---` left, `---:` right, `:---:` center), then one or more body rows. Keep the column count small and the cells short. Inline `code` is allowed inside cells; write a literal `|` outside backticks as `\|`. Leave a blank line after the table before the next sentence. If that sentence uses `|` as an operator or separator, wrap the fragment in single backticks, as in `A | B`. When the data has both row and column labels, put column labels in the header row, row labels in the first column, leave the top-left header cell empty, and keep outer pipes (`| ... |`) on every row — both parsers need those outer pipes when a leading or trailing cell is empty. Do not flatten a 2D grid into a two-column `Cell | Value` or `Key | Value` list. Leave the corner empty only for those grids; a truth table or a database table keeps a name in the first header cell.
          Bad 2D grid:
          | Cell | Value |
          | --- | --- |
          | A1 | 2 |
          | B1 | 5 |
          Good 2D grid:
          | | A | B |
          | :---: | ---: | ---: |
          | 1 | 2 | 5 |
          | 2 | 3 | 6 |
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
        - Order: the prompt asks the student to put the steps in order. Each choice is one step, not a whole sequence. Write 3 to 5 steps. The JSON array order is the correct order. The student sees those steps shuffled. Never put the complete program, solution, or ordered steps inside the prompt — state only the goal and any pre-existing inputs, because showing the solved code gives away the answer. Exactly one order reaches the goal. Each step needs the result of the step before it, so swapping any two steps breaks the result or makes a step impossible. If two steps could happen in either order, merge them, drop one, or pick another procedure. Do not ask in what order to type, write, or prepare things: typing order does not matter, only where each line ends up. For a program, the steps are the program lines themselves, and the order is their place in the program, where each line uses what an earlier line produced. Program-line questions need a strict linear data-dependency chain: every line after the first must consume a variable or state produced or modified by the immediately preceding line, not a branching or diamond graph where two independent lines feed a third. Steps are shown one per line. For code lines inside a block (loop, condition, or function body), preserve standard leading indentation using spaces before the opening backtick — 4 spaces per level in Python, 2 spaces per level in Pascal/PascalABC.NET (for example, "    `print(i)`" or "  `s := s + i;`"); top-level lines and non-code prose steps have no leading spaces. Keep the sequence challenging even with indentation shown: include at least two ordered steps at the same indent level (such as multiple statements inside the block, or setup before and output after the block) so indentation alone does not give away the order. A step does not say where it goes (on the next line, first, finally). If a step names a variable, an index, an assignment, or a short condition, wrap that fragment in single backticks. Bad: each choice is a complete sequence, or the prompt asks what the steps produce, or the answer is a single next action, or a step leaves a[i] mod x = 0 unmarked. Bad: «Записать строку `from robot import *`», «Записать строку `while is_wall_right():`» — these lines can be typed in any order. Bad: two independent steps such as choosing a layer and making a selection. Bad: `a = int(input())`, `b = int(input())`, `s = a + b`, `print(s)` — swapping the first two lines yields an identical program because both reads are unnamed and `+` is commutative; the same applies to independent initializations such as `a = 5` and `b = 10`. Good: four short steps for one procedure, listed in the order that works, with code fragments marked, where each step uses the result of the one before it. Good (strict chain): `x = int(input())`, `y = x * 2`, `z = y + 3`, `print(z)`, or merged input `a, b = map(int, input().split())`, `s = a + b`, `print(s)`. Every code line must be natural, idiomatic classroom code — never add an artificial, redundant, or self-canceling expression solely to force a dependency between lines (such as `i = n - n`, `i = n // n`, `x = a - a + 1`, or `s = n * 0`). When a loop or algorithm would otherwise start with two independent initializations (such as `n = int(input())` and `i = 1`), either state one value as already given in the prompt (for example, the prompt says `n` already holds a positive integer, and the steps are `i = 1`, `while i <= n:`, "    `print(i)`", "    `i = i + 1`"), or use a naturally single-variable loop such as a countdown (`n = int(input())`, `while n > 0:`, "    `print(n)`", "    `n = n - 1`"), or pick another naturally sequential procedure where each step genuinely consumes the previous step's result. Bad: `n = int(input())`, `i = n - n`, `while i < n:` — `i = n - n` is an artificial trick written only to fake a dependency on `n`. Good (given input): the prompt states that `n` already holds a positive integer; steps are `i = 1`, `while i <= n:`, "    `print(i)`", "    `i = i + 1`". Good (countdown): `n = int(input())`, `while n > 0:`, "    `print(n)`", "    `n = n - 1`".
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
        - multiple-choice: at least three choices, at least one with isCorrect true, no acceptedAnswer.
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
                  "openTextRule": { "mode": "numeric" },
                  "acceptedAnswer": "4"{{pointsJson2}}
                },
                {
                  "prompt": "Put these steps in order so the saved photo has only the sky inverted.",
                  "type": "order",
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
