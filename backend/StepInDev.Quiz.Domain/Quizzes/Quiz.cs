namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class Quiz
{
    private readonly List<Question> _questions = [];

    private Quiz()
    {
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public Guid? FolderId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<Question> Questions => _questions;

    public static Quiz Create(TimeProvider timeProvider, Guid? folderId = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        var now = timeProvider.GetUtcNow();
        return new Quiz
        {
            Id = Guid.NewGuid(),
            Title = string.Empty,
            FolderId = folderId,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void MoveToFolder(Guid? folderId, DateTimeOffset now)
    {
        FolderId = folderId;
        UpdatedAt = now;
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
                throw new InvalidQuizException("Нужен идентификатор вопроса.");
            }

            if (!questionIds.Add(question.Id))
            {
                throw new InvalidQuizException($"Повторяющийся идентификатор вопроса «{question.Id}».");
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
                    throw new InvalidQuizException($"У вопроса «{question.Id}» больше одного верного варианта.");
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
                    throw new InvalidQuizException($"У вопроса «{question.Id}» есть варианты.");
                }

                break;
            case QuestionType.Order:
                EnsureEmptyAcceptedAnswer(question);
                if (question.Choices.Count < 3)
                {
                    throw new InvalidQuizException($"Вопрос «{question.Id}» должен содержать не меньше 3 шагов.");
                }

                if (CountCorrectChoices(question, choiceIds) > 0)
                {
                    throw new InvalidQuizException($"У вопроса «{question.Id}» отмечен верный вариант.");
                }

                EnsureEmptyMatches(question);
                break;
            case QuestionType.Matching:
                EnsureEmptyAcceptedAnswer(question);
                if (question.Choices.Count < 3)
                {
                    throw new InvalidQuizException($"Вопрос «{question.Id}» должен содержать не меньше 3 пар.");
                }

                if (question.Choices.Count > 5)
                {
                    throw new InvalidQuizException($"Вопрос «{question.Id}» должен содержать не больше 5 пар.");
                }

                if (CountCorrectChoices(question, choiceIds) > 0)
                {
                    throw new InvalidQuizException($"У вопроса «{question.Id}» отмечен верный вариант.");
                }

                EnsureMatches(question);
                break;
            default:
                throw new InvalidQuizException($"У вопроса «{question.Id}» неподдерживаемый тип «{question.Type}».");
        }
    }

    private static void EnsureEmptyAcceptedAnswer(Question question)
    {
        if (question.AcceptedAnswer.Length > 0)
        {
            throw new InvalidQuizException($"У вопроса «{question.Id}» указан верный ответ.");
        }
    }

    private static int CountCorrectChoices(Question question, HashSet<Guid> choiceIds)
    {
        var correctCount = 0;
        foreach (var choice in question.Choices)
        {
            if (choice.Id == Guid.Empty)
            {
                throw new InvalidQuizException("Нужен идентификатор варианта.");
            }

            if (!choiceIds.Add(choice.Id))
            {
                throw new InvalidQuizException($"Повторяющийся идентификатор варианта «{choice.Id}».");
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
                throw new InvalidQuizException($"У вопроса «{question.Id}» указано соответствие.");
            }
        }
    }

    private static void EnsureMatches(Question question)
    {
        foreach (var choice in question.Choices)
        {
            if (choice.Match.Length == 0)
            {
                throw new InvalidQuizException($"У пары вопроса «{question.Id}» нет значения.");
            }
        }
    }
}
