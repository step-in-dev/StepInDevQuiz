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
        - Open-text: prefer a one-token acceptedAnswer (Paris, TTS, 3.14). Two tokens are allowed when that is the real term (синтез речи, New York). Do not glue words together (синтезречи is wrong). A two-token answer is a name or a fixed term, not several values from program output (not 1 3). If the true answer needs more than two tokens, rewrite the question or use a choice question. Do not drop words from a longer answer.
        - Open-text answers are the bare value (42, Hello, 0): no quotes, no units, no sentence. The prompt says how to write it, in the same wording as the question: one token means that value only; two tokens mean one line with a single space between them (New York, not NewYork and not a quoted "New York"). Do not join printed lines into one acceptedAnswer. If the result needs a sentence or more than two tokens, use a choice question. Wrong choices are nearby mistakes (off by one, the other variable, the tool applied to the wrong layer).
        - Prompt and choice text stay plain sentences.
        - A command, flag, operator, variable, index, assignment, or short expression is wrapped in single backticks, as in `print(a + 2)`, `a[i]`, `k := 0`, and `a[i] mod x = 0`. Wrap the whole fragment once, not each token. The same applies to choice text, order steps, matching terms, and matching meanings.
        - Do not leave those fragments unmarked. Bad: "увеличивать счётчик, когда a[i] mod x = 0". Good: "увеличивать счётчик, когда `a[i] mod x = 0`".
        - Do not wrap a whole sentence or a menu name.
        - A program of more than one line is wrapped in a fence: a line that is only ```, the lines of the program, then a line that is only ```. Those lines sit inside the JSON string with newline characters.
        - Those two marks are the only markdown. Do not wrap the JSON reply in a fence.
        """;

    /// <summary>
    /// Order and Matching constraints shared by generation and variant prompts.
    /// </summary>
    public const string OrderAndMatchingStyle = """
        - Order: the prompt asks the student to put the steps in order. Each choice is one step, not a whole sequence. Write 3 to 5 steps. The JSON array order is the correct order. The student sees those steps shuffled. Exactly one order reaches the goal. Each step needs the result of the step before it, so swapping any two steps breaks the result or makes a step impossible. If two steps could happen in either order, merge them, drop one, or pick another procedure. Do not ask in what order to type, write, or prepare things: typing order does not matter, only where each line ends up. For a program, the steps are the program lines themselves, and the order is their place in the program, where each line uses what an earlier line produced. Steps are shown one per line without indentation; do not rely on indentation for nesting. A step does not say where it goes (on the next line, first, finally). If a step names a variable, an index, an assignment, or a short condition, wrap that fragment in single backticks. Before writing an Order question, check each adjacent pair of steps. If swapping them still reaches the goal, rewrite the steps.
        - Matching: the prompt asks the student to match each term to its meaning. Each choice text is one term; match is that term's meaning. Write 3 to 6 pairs. Terms are distinct. Meanings are distinct. A meaning does not restate the term. The JSON array order is the term order. The student sees those terms in that order and the meanings shuffled. The prompt names what is being matched (for example, the parts of a `for` loop header) without mentioning the lesson or the topic. Names come from the topic or the materials. No isCorrect and no acceptedAnswer.
        """;
}
