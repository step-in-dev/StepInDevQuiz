using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizAnalyticsAccumulator
{
    public static Dictionary<Guid, T> LastWins<T>(IEnumerable<T> items, Func<T, Guid> key)
    {
        var map = new Dictionary<Guid, T>();
        foreach (var item in items)
        {
            map[key(item)] = item;
        }

        return map;
    }
}

internal sealed class QuestionBucket
{
    private QuestionBucket(Guid id, QuizSnapshotQuestion definition, bool isDeleted, string? currentImageId = null)
    {
        Id = id;
        Definition = definition;
        IsDeleted = isDeleted;
        CurrentImageId = currentImageId;
    }

    public Guid Id { get; }

    public QuizSnapshotQuestion Definition { get; private set; }

    public QuizSnapshotQuestion? LatestSnapshot { get; private set; }

    public QuestionType AnalyticsType => LatestSnapshot?.Type ?? Definition.Type;

    public QuizSnapshotQuestion AnalyticsShape =>
        LatestSnapshot is { } snapshot && snapshot.Type != Definition.Type
            ? snapshot
            : Definition;

    public QuizSnapshotQuestion CorrectnessSource => LatestSnapshot ?? Definition;

    public bool IsDeleted { get; }

    public DateTimeOffset LatestSnapshotAt { get; private set; }

    public string? CurrentImageId { get; }

    public int SeenCount { get; private set; }

    public int CorrectCount { get; private set; }

    public int WrongCount { get; private set; }

    public int SkippedCount { get; private set; }

    public int AnsweredCount => CorrectCount + WrongCount;

    public Dictionary<Guid, int> ChoiceCounts { get; } = [];

    public Dictionary<Guid, string> OrphanChoiceText { get; } = [];

    public Dictionary<string, TextGroup> WrongTexts { get; } = new(StringComparer.Ordinal);

    public Dictionary<Guid, MatchingTermStats> MatchingTerms { get; } = [];

    public Dictionary<string, SequenceGroup> WrongSequences { get; } = new(StringComparer.Ordinal);

    public static QuestionBucket FromCurrent(Question question)
    {
        var definition = new QuizSnapshotQuestion(
            question.Id,
            question.Prompt,
            question.Type,
            question.AcceptedAnswer,
            question.Choices
                .OrderBy(choice => choice.Order)
                .Select(choice => new QuizSnapshotChoice(
                    choice.Id,
                    choice.Text,
                    choice.IsCorrect,
                    choice.Match))
                .ToList(),
            question.Points,
            question.OpenTextRule);
        return new QuestionBucket(question.Id, definition, isDeleted: false, question.ImageId);
    }

    public static QuestionBucket FromSnapshot(QuizSnapshotQuestion question, DateTimeOffset submittedAt)
    {
        var bucket = new QuestionBucket(question.Id, question, isDeleted: true)
        {
            LatestSnapshotAt = submittedAt,
            LatestSnapshot = question
        };
        return bucket;
    }

    public void NoteSnapshot(QuizSnapshotQuestion question, DateTimeOffset submittedAt)
    {
        if (submittedAt >= LatestSnapshotAt)
        {
            LatestSnapshotAt = submittedAt;
            LatestSnapshot = question;
            if (IsDeleted)
            {
                Definition = question;
            }
        }
    }

    public void AddAttempt(
        QuizSnapshotQuestion snapshotQuestion,
        SubmittedAnswer? answer,
        QuestionGrade? questionGrade)
    {
        SeenCount++;
        var isCorrect = questionGrade?.IsCorrect == true;
        var hasAnswer = SubmittedAnswerRules.HasReceivedAnswer(snapshotQuestion, answer);
        if (isCorrect)
        {
            CorrectCount++;
        }
        else if (hasAnswer)
        {
            WrongCount++;
        }
        else
        {
            SkippedCount++;
        }

        switch (snapshotQuestion.Type)
        {
            case QuestionType.SingleChoice:
                AddSingleChoice(snapshotQuestion, answer);
                break;
            case QuestionType.MultipleChoice:
                AddMultipleChoice(snapshotQuestion, answer);
                break;
            case QuestionType.OpenText:
                if (!isCorrect && hasAnswer)
                {
                    AddOpenTextWrong(snapshotQuestion, answer!.Text);
                }

                break;
            case QuestionType.Matching:
                AddMatching(snapshotQuestion, answer, hasAnswer);
                break;
            case QuestionType.Order:
                if (!isCorrect && hasAnswer)
                {
                    AddWrongSequence(snapshotQuestion, answer!);
                }

                break;
        }
    }

    private void AddSingleChoice(QuizSnapshotQuestion snapshotQuestion, SubmittedAnswer? answer)
    {
        if (answer?.ChoiceIds is not { Count: 1 })
        {
            return;
        }

        var selected = answer.ChoiceIds[0];
        if (selected == Guid.Empty)
        {
            return;
        }

        ChoiceCounts[selected] = ChoiceCounts.GetValueOrDefault(selected) + 1;
        RememberChoiceText(snapshotQuestion, selected);
    }

    private void AddMultipleChoice(QuizSnapshotQuestion snapshotQuestion, SubmittedAnswer? answer)
    {
        var seen = new HashSet<Guid>();
        foreach (var selected in answer?.ChoiceIds ?? [])
        {
            if (selected == Guid.Empty || !seen.Add(selected))
            {
                continue;
            }

            ChoiceCounts[selected] = ChoiceCounts.GetValueOrDefault(selected) + 1;
            RememberChoiceText(snapshotQuestion, selected);
        }
    }

    private void AddMatching(
        QuizSnapshotQuestion snapshotQuestion,
        SubmittedAnswer? answer,
        bool hasAnswer)
    {
        if (!hasAnswer)
        {
            return;
        }

        var submitted = answer?.ChoiceIds ?? [];
        var byId = QuizAnalyticsAccumulator.LastWins(snapshotQuestion.Choices, choice => choice.Id);
        for (var index = 0; index < snapshotQuestion.Choices.Count; index++)
        {
            var termChoice = snapshotQuestion.Choices[index];
            if (!MatchingTerms.TryGetValue(termChoice.Id, out var term))
            {
                term = new MatchingTermStats();
                MatchingTerms[termChoice.Id] = term;
            }

            if (index >= submitted.Count)
            {
                continue;
            }

            var submittedId = submitted[index];
            if (submittedId == Guid.Empty)
            {
                continue;
            }

            if (submittedId == termChoice.Id)
            {
                term.CorrectCount++;
                continue;
            }

            term.WrongCount++;
            var matchText = byId.TryGetValue(submittedId, out var meaning)
                && !string.IsNullOrWhiteSpace(meaning.Match)
                ? meaning.Match
                : submittedId.ToString();
            AddWrongText(term.WrongMatches, matchText);
        }
    }

    private void AddWrongSequence(QuizSnapshotQuestion snapshotQuestion, SubmittedAnswer answer)
    {
        var byId = QuizAnalyticsAccumulator.LastWins(snapshotQuestion.Choices, choice => choice.Id);
        var texts = new List<string>();
        var keyParts = new List<string>();
        foreach (var choiceId in answer.ChoiceIds ?? [])
        {
            keyParts.Add(choiceId.ToString());
            if (byId.TryGetValue(choiceId, out var choice))
            {
                texts.Add(choice.Text);
            }
            else
            {
                var canonical = Definition.Choices.FirstOrDefault(item => item.Id == choiceId);
                texts.Add(canonical?.Text ?? choiceId.ToString());
            }
        }

        var key = string.Join('\u001f', keyParts);
        if (WrongSequences.TryGetValue(key, out var group))
        {
            group.Count++;
            return;
        }

        WrongSequences[key] = new SequenceGroup(texts, 1);
    }

    private void RememberChoiceText(QuizSnapshotQuestion snapshotQuestion, Guid choiceId)
    {
        if (Definition.Choices.Any(choice => choice.Id == choiceId)
            || OrphanChoiceText.ContainsKey(choiceId))
        {
            return;
        }

        var snapshotChoice = snapshotQuestion.Choices.FirstOrDefault(choice => choice.Id == choiceId);
        if (snapshotChoice is not null)
        {
            OrphanChoiceText[choiceId] = snapshotChoice.Text;
        }
    }

    private void AddOpenTextWrong(QuizSnapshotQuestion snapshotQuestion, string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return;
        }

        var display = snapshotQuestion.OpenTextRule?.Mode == OpenTextMode.ProgramOutput
            ? raw
            : raw.Trim();
        var key = OpenTextMatcher.GroupingKey(raw, snapshotQuestion.OpenTextRule);
        if (display.Length == 0 || key.Length == 0)
        {
            return;
        }

        AddWrongText(WrongTexts, key, display);
    }

    private static void AddWrongText(Dictionary<string, TextGroup> groups, string? text)
    {
        var trimmed = text?.Trim();
        AddWrongText(groups, trimmed, trimmed);
    }

    private static void AddWrongText(Dictionary<string, TextGroup> groups, string? key, string? display)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(display))
        {
            return;
        }

        if (!groups.TryGetValue(key, out var group))
        {
            groups[key] = new TextGroup(display);
            return;
        }

        group.Add(display);
    }
}

internal sealed class TextGroup
{
    private readonly Dictionary<string, int> _casings = new(StringComparer.Ordinal);

    public TextGroup(string original)
    {
        BestText = original;
        _casings[original] = 1;
        Total = 1;
    }

    public string BestText { get; private set; }

    public int Total { get; private set; }

    public void Add(string original)
    {
        Total++;
        var count = _casings.GetValueOrDefault(original) + 1;
        _casings[original] = count;
        if (count > _casings.GetValueOrDefault(BestText))
        {
            BestText = original;
        }
    }
}

internal sealed class MatchingTermStats
{
    public int CorrectCount { get; set; }

    public int WrongCount { get; set; }

    public Dictionary<string, TextGroup> WrongMatches { get; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class SequenceGroup
{
    public SequenceGroup(IReadOnlyList<string> sequence, int count)
    {
        Sequence = sequence;
        Count = count;
    }

    public IReadOnlyList<string> Sequence { get; }

    public int Count { get; set; }
}
