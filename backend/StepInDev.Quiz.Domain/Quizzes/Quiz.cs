namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class Quiz
{
    private readonly List<Question> _questions = [];

    private Quiz()
    {
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<Question> Questions => _questions;

    public static Quiz Create(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        var now = timeProvider.GetUtcNow();
        return new Quiz
        {
            Id = Guid.NewGuid(),
            Title = string.Empty,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void ReplaceContent(string title, IReadOnlyList<Question> questions, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(questions);
        EnsureValidStructure(questions);

        Title = title ?? string.Empty;
        UpdatedAt = now;

        var incomingIds = questions.Select(question => question.Id).ToHashSet();
        _questions.RemoveAll(question => !incomingIds.Contains(question.Id));

        var existingById = _questions.ToDictionary(question => question.Id);
        var next = new List<Question>(questions.Count);
        var order = 0;
        foreach (var incoming in questions)
        {
            if (existingById.TryGetValue(incoming.Id, out var existing))
            {
                existing.ReplaceWith(incoming, order);
                next.Add(existing);
            }
            else
            {
                incoming.SetOrder(order);
                next.Add(incoming);
            }

            order++;
        }

        OrderedCollection.Sync(_questions, next);
    }

    private static void EnsureValidStructure(IReadOnlyList<Question> questions)
    {
        var questionIds = new HashSet<Guid>();
        var choiceIds = new HashSet<Guid>();

        foreach (var question in questions)
        {
            if (question.Id == Guid.Empty)
            {
                throw new InvalidQuizException("Question id is required.");
            }

            if (!questionIds.Add(question.Id))
            {
                throw new InvalidQuizException($"Duplicate question id '{question.Id}'.");
            }

            EnsureQuestionContent(question, choiceIds);
        }
    }

    private static void EnsureQuestionContent(Question question, HashSet<Guid> choiceIds)
    {
        switch (question.Type)
        {
            case QuestionType.SingleChoice:
                EnsureEmptyAcceptedAnswer(question);
                if (CountCorrectChoices(question, choiceIds) > 1)
                {
                    throw new InvalidQuizException($"Question '{question.Id}' has more than one correct choice.");
                }

                EnsureEmptyMatches(question);
                break;
            case QuestionType.MultipleChoice:
                EnsureEmptyAcceptedAnswer(question);
                CountCorrectChoices(question, choiceIds);
                EnsureEmptyMatches(question);
                break;
            case QuestionType.OpenText:
                if (question.Choices.Count > 0)
                {
                    throw new InvalidQuizException($"Question '{question.Id}' has choices.");
                }

                break;
            case QuestionType.Order:
                EnsureEmptyAcceptedAnswer(question);
                if (question.Choices.Count < 3)
                {
                    throw new InvalidQuizException($"Question '{question.Id}' must include at least 3 steps.");
                }

                if (CountCorrectChoices(question, choiceIds) > 0)
                {
                    throw new InvalidQuizException($"Question '{question.Id}' has a correct choice.");
                }

                EnsureEmptyMatches(question);
                break;
            case QuestionType.Matching:
                EnsureEmptyAcceptedAnswer(question);
                if (question.Choices.Count < 3)
                {
                    throw new InvalidQuizException($"Question '{question.Id}' must include at least 3 pairs.");
                }

                if (question.Choices.Count > 5)
                {
                    throw new InvalidQuizException($"Question '{question.Id}' must include at most 5 pairs.");
                }

                if (CountCorrectChoices(question, choiceIds) > 0)
                {
                    throw new InvalidQuizException($"Question '{question.Id}' has a correct choice.");
                }

                EnsureMatches(question);
                break;
            default:
                throw new InvalidQuizException($"Question '{question.Id}' has unsupported type '{question.Type}'.");
        }
    }

    private static void EnsureEmptyAcceptedAnswer(Question question)
    {
        if (question.AcceptedAnswer.Length > 0)
        {
            throw new InvalidQuizException($"Question '{question.Id}' has an accepted answer.");
        }
    }

    private static int CountCorrectChoices(Question question, HashSet<Guid> choiceIds)
    {
        var correctCount = 0;
        foreach (var choice in question.Choices)
        {
            if (choice.Id == Guid.Empty)
            {
                throw new InvalidQuizException("Choice id is required.");
            }

            if (!choiceIds.Add(choice.Id))
            {
                throw new InvalidQuizException($"Duplicate choice id '{choice.Id}'.");
            }

            if (choice.IsCorrect)
            {
                correctCount++;
            }
        }

        return correctCount;
    }

    private static void EnsureEmptyMatches(Question question)
    {
        foreach (var choice in question.Choices)
        {
            if (choice.Match.Length > 0)
            {
                throw new InvalidQuizException($"Question '{question.Id}' has a match.");
            }
        }
    }

    private static void EnsureMatches(Question question)
    {
        foreach (var choice in question.Choices)
        {
            if (choice.Match.Length == 0)
            {
                throw new InvalidQuizException($"Question '{question.Id}' pair is missing a match.");
            }
        }
    }
}
