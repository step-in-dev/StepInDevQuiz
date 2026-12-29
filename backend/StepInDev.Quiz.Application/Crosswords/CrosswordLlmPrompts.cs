using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

internal static class CrosswordLlmPrompts
{
    internal static string BuildWordsSystemPrompt(
        bool hasMaterials,
        string? teacherInstructions)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules("stop calling tools and write the crossword from the topic directly");
        var intro = hasMaterials
            ? $"""
            You generate school crossword word lists from a teacher-supplied materials folder.

            {MaterialPromptGuidance.ToolCatalogBlock}

            {searchRules}
            When that text has enough standalone single-word terms for the requested number of words, reply with the crossword json only. Do not wrap it in markdown.
            Names, terms, and spelling come from the materials. Do not replace them with a synonym from another book. Skip a materials term written in another alphabet rather than using it as a crossword word.
            """
            : """
            You generate school crossword word lists. Reply with a json object only.
            """;

        var languageRule = hasMaterials
            ? """
            - Write title, words, and clues in the language of the materials. If the teacher's topic text under "Topic and focus" explicitly asks for another language, use that language instead.
            """
            : """
            - Write title, words, and clues in the same language as the teacher's topic text under "Topic and focus". If that topic explicitly asks for another language, use that language instead.
            """;
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        return $$"""
            {{intro}}

            JSON shape:
            {
              "title": "Crossword title",
              "entries": [
                { "word": "PROCESSOR", "clue": "the main chip of a computer" },
                { "word": "MONITOR", "clue": "a screen that shows the image" }
              ]
            }

            Rules:
            - title and every word and clue must be non-empty.
            - Return exactly the requested number of entries.
            - Output compact minified JSON on a single line without indentation or extra whitespace outside string values.
            - Each word is one token: letters, digits, hyphen (-), and apostrophe (', when orthographically required, e.g. Belarusian КАМП'ЮТАР or Ukrainian ПАМ'ЯТЬ) only. No spaces.
            - Pick only standalone single-word terms. If a concept is a multi-word phrase whose modifier carries the meaning, skip it. Do not drop an adjective or qualifier, and do not glue the words together.
            - Prefer the canonical base form: a singular nominative noun, or an established single-token term or abbreviation written in the crossword's alphabet. Do not use a plural or a standalone adjective unless the term itself is only used that way.
            - Word length is {{CrosswordLimits.MinWordLength}} to {{CrosswordLimits.MaxWordLength}} characters after trimming.
            - Clue length is at most {{CrosswordLimits.MaxClueLength}} characters.
            - Each clue is a single line: no CR or LF characters.
            - Words are unique after uppercasing (and removing Spanish vowel accents).
            - Language orthography: in Russian crosswords replace Ё with Е; in Belarusian keep Ё distinct from Е and preserve required apostrophes ('); in Ukrainian preserve required apostrophes ('); in Spanish keep Ñ distinct and write vowels without acute or diaeresis accents (A, E, I, O, U — e.g. CODIGO, FUNCION, PINGUINO, DISEÑO).
            - Prefer words that share letters so they can intersect in a crossword grid.
            - A clue must not contain its own answer or any other answer from the crossword — neither verbatim nor as an inflected or same-root form (for example, if AFRICA is in the crossword, do not mention "in Africa" in the clue for LIMPOPO).
            - Write each clue independently: do not mirror wording or cross-reference another entry's clue (for example, do not define FOX via "bitten by a wasp" and WASP via "bit the red predator"), and vary phrasing across clues instead of repeating the same stock noun.
            - Keep every word and clue factually accurate and grounded in the requested topic or work: do not invent plot or subject details, do not pad with generic off-topic dictionary clues, and do not pick a diminutive or near-synonym when the clue equally fits a simpler base word.
            - Each clue uniquely identifies that exact single word: not a narrower multi-word subtype, and not a definition that fits many other terms.
              Bad: { "word": "EDITOR", "clue": "a program for creating web pages without knowing markup" } — that describes a visual editor, not any editor.
              Good: skip the multi-word phrase and pick another standalone term from the topic (TAG, BROWSER) whose clue uniquely identifies that word.
            - Clues are short classroom definitions, not riddles and not jokes.
            {{languageRule}}
            - Every word must be in that language and use a single alphabet/script (for example, all Cyrillic or all Latin). Never mix scripts across words or inside one word (such as HTML-ТЕГ), because words in different alphabets cannot intersect on a crossword grid.
            - If a term or abbreviation from the topic or materials is normally written in another alphabet (for example, HTML, CSS, URL, or HTTP in a Cyrillic crossword), skip it as a crossword word and pick another standalone term written in the crossword's alphabet instead. Do not transliterate it into a non-standard spelling (such as ХТМЛ). Foreign-script terms may still appear in clues when needed.
            - Do not wrap the JSON reply in a markdown fence.
            {{teacherBlock}}
            """;
    }

    internal static string BuildWordsUserPrompt(string prompt, int wordCount, bool hasMaterials, string? materialFilesSummary = null)
    {
        var materials = hasMaterials
            ? MaterialPromptGuidance.FormatUserMaterialsBlock(
                "Read the matching lines once, then write the words. Names and terms come from those lines.",
                materialFilesSummary)
            : string.Empty;

        return $"""
            Number of words: {wordCount}
            Return exactly {wordCount} entries.
            {materials}
            Topic and focus:
            {prompt}
            """;
    }

    internal static string BuildCluesSystemPrompt(bool hasMaterials, string? teacherInstructions)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules("stop calling tools and write the clues from the given words and topic directly");
        var intro = hasMaterials
            ? $"""
            You write crossword clues for a teacher-supplied list of words, using an optional materials folder.

            {MaterialPromptGuidance.ToolCatalogBlock}

            {searchRules}
            When that text is enough for the clues, reply with the crossword json only. Do not wrap it in markdown.
            Names, terms, and spelling come from the materials when they cover a word.
            """
            : """
            You write crossword clues for a teacher-supplied list of words. Reply with a json object only.
            """;

        var languageRule = hasMaterials
            ? """
            - Write clues in the language of the materials. If the teacher's topic text under "Topic and focus" explicitly asks for another language, use that language instead.
            """
            : """
            - Write clues in the same language as the words, existing clues, and any teacher topic text. If the topic explicitly asks for another language, use that language instead.
            """;
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        return $$"""
            {{intro}}

            JSON shape:
            {
              "entries": [
                { "word": "PROCESSOR", "clue": "the main chip of a computer" },
                { "word": "MONITOR", "clue": "a screen that shows the image" }
              ]
            }

            Rules:
            - Return one entry for each requested word. Do not add, drop, or rename words.
            - Output compact minified JSON on a single line without indentation or extra whitespace outside string values.
            - Copy each word exactly as given (you may uppercase it).
            - Clue length is at most {{CrosswordLimits.MaxClueLength}} characters.
            - Each clue is a single line: no CR or LF characters.
            - A clue must not contain its own answer or any other answer in the crossword (including any existing clues' answers) — neither verbatim nor as an inflected or same-root form.
            - Write each clue independently: do not mirror wording or cross-reference another entry's clue, keep facts accurate to the topic or materials, and vary phrasing instead of repeating the same stock noun across entries.
            - Each clue defines that exact given word: not a narrower multi-word subtype that contains it, and not a definition so vague it fits many other terms.
            - Clues are short classroom definitions, not riddles and not jokes.
            - Match the style of any existing clues in the user message.
            {{languageRule}}
            - Do not wrap the JSON reply in a markdown fence.
            {{teacherBlock}}
            """;
    }

    internal static string BuildCluesUserPrompt(
        IReadOnlyList<string> words,
        IReadOnlyList<CrosswordEntry> existingEntries,
        string prompt,
        bool hasMaterials,
        string? materialFilesSummary = null)
    {
        var materials = hasMaterials
            ? MaterialPromptGuidance.FormatUserMaterialsBlock(
                "Read the matching lines once, then write the clues.",
                materialFilesSummary)
            : string.Empty;

        var topic = prompt.Length == 0
            ? string.Empty
            : $"""

              Topic and focus:
              {prompt}
              """;

        var existing = existingEntries.Count == 0
            ? string.Empty
            : $"""

              Existing clues (style and forbidden answers; do not change these words and do not name them in new clues):
              {string.Join('\n', existingEntries.Select(entry => $"{entry.Answer} — {entry.Clue}"))}
              """;

        return $"""
            Write a clue for each of these words:
            {string.Join('\n', words)}
            {existing}{topic}{materials}
            """;
    }
}
