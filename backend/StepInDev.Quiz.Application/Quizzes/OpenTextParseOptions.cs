using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record OpenTextParseOptions(
    bool DropLongOpenText = false,
    OpenTextRule? EnforcedRule = null,
    int MaxProgramOutputLines = GeneratedOpenTextParser.MaxGeneratedProgramOutputLines,
    int MaxProgramOutputChars = GeneratedOpenTextParser.MaxGeneratedProgramOutputChars);
