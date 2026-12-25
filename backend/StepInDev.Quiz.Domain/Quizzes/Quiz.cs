namespace StepInDev.Quiz.Domain.Quizzes;

public sealed class Quiz
{
    private readonly List<Question> _questions = [];

    private Quiz()
    {
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public Guid? FolderId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public QuizMode Mode { get; private set; }

    public int TimeLimitMinutes { get; private set; }

    public Guid? MarkScaleId { get; private set; }

    public QuestionShuffle QuestionShuffle { get; private set; }

    public IReadOnlyList<Question> Questions => _questions;

    public static Quiz Create(
        TimeProvider timeProvider,
        Guid? folderId = null,
        QuizMode mode = QuizMode.Control,
        int timeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes,
        Guid? markScaleId = null,
        QuestionShuffle questionShuffle = QuestionShuffle.All,
        string? code = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        EnsureValidMode(mode);
        EnsureValidTimeLimit(timeLimitMinutes);
        EnsureValidQuestionShuffle(questionShuffle);

        var now = timeProvider.GetUtcNow();
        return new Quiz
        {
            Id = Guid.NewGuid(),
            Code = ResolveCode(code),
            Title = string.Empty,
            FolderId = folderId,
            CreatedAt = now,
            UpdatedAt = now,
            Mode = mode,
            TimeLimitMinutes = timeLimitMinutes,
            MarkScaleId = markScaleId,
            QuestionShuffle = questionShuffle
        };
    }

    public void SetTakingSettings(
        QuizMode mode,
        int timeLimitMinutes,
        Guid? markScaleId,
        QuestionShuffle questionShuffle,
        DateTimeOffset now)
    {
        EnsureValidMode(mode);
        EnsureValidTimeLimit(timeLimitMinutes);
        EnsureValidQuestionShuffle(questionShuffle);
        Mode = mode;
        TimeLimitMinutes = timeLimitMinutes;
        MarkScaleId = markScaleId;
        QuestionShuffle = questionShuffle;
        UpdatedAt = now;
    }

    private static void EnsureValidMode(QuizMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new InvalidQuizException($"Неизвестный режим теста «{mode}».");
        }
    }

    private static void EnsureValidQuestionShuffle(QuestionShuffle questionShuffle)
    {
        if (!Enum.IsDefined(questionShuffle))
        {
            throw new InvalidQuizException($"Неизвестный порядок вопросов «{questionShuffle}».");
        }
    }

    private static void EnsureValidTimeLimit(int timeLimitMinutes)
    {
        if (timeLimitMinutes is < QuizLimits.MinTimeLimitMinutes or > QuizLimits.MaxTimeLimitMinutes)
        {
            throw new InvalidQuizException(
                $"Ограничение времени — от {QuizLimits.MinTimeLimitMinutes} до {QuizLimits.MaxTimeLimitMinutes} минут.");
        }
    }

    public void RegenerateCode(DateTimeOffset now)
    {
        Code = JoinCode.Generate();
        UpdatedAt = now;
    }

    public void SetCode(string code, DateTimeOffset now)
    {
        Code = ResolveCode(code);
        UpdatedAt = now;
    }

    private static string ResolveCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return JoinCode.Generate();
        }

        return JoinCode.TryNormalizeUserCode(code)
            ?? throw new InvalidQuizException("Некорректный код теста.");
    }

    public void MoveToFolder(Guid? folderId, DateTimeOffset now)
    {
        FolderId = folderId;
        UpdatedAt = now;
    }

    public void ReplaceContent(string title, IReadOnlyList<Question> questions, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(questions);
        EnsureIntegrity(questions);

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

    public bool TryAddOpenTextAcceptedAnswer(Guid questionId, string answer, DateTimeOffset now)
    {
        var question = _questions.FirstOrDefault(item => item.Id == questionId);
        if (question is null || !question.TryAddAcceptedAnswer(answer))
        {
            return false;
        }

        UpdatedAt = now;
        return true;
    }

    public IReadOnlyList<QuizIssue> EvaluateReadiness() => QuizReadiness.Evaluate(_questions);

    public bool IsReady() => QuizReadiness.IsReady(_questions);

    private static void EnsureIntegrity(IReadOnlyList<Question> questions)
    {
        if (questions.Count > QuizLimits.MaxQuestionsPerQuiz)
        {
            throw new InvalidQuizException(
                $"В тесте не больше {QuizLimits.MaxQuestionsPerQuiz} вопросов.");
        }

        var questionIds = new HashSet<Guid>();
        var choiceIds = new HashSet<Guid>();

        for (var index = 0; index < questions.Count; index++)
        {
            var question = questions[index];
            var questionNumber = index + 1;

            if (question.Id == Guid.Empty)
            {
                throw new InvalidQuizException("Нужен идентификатор вопроса.");
            }

            if (!questionIds.Add(question.Id))
            {
                throw new InvalidQuizException($"Повторяющийся идентификатор вопроса «{question.Id}».");
            }

            if (question.Choices.Count > QuizLimits.MaxChoicesPerQuestion)
            {
                throw new InvalidQuizException(
                    $"У вопроса {questionNumber} не больше {QuizLimits.MaxChoicesPerQuestion} вариантов.");
            }

            if (question.Points < QuizLimits.MinQuestionPoints
                || question.Points > QuizLimits.MaxQuestionPoints)
            {
                throw new InvalidQuizException(
                    $"У вопроса {questionNumber} баллы должны быть от {QuizLimits.MinQuestionPoints} до {QuizLimits.MaxQuestionPoints}.");
            }

            if (!QuizImage.IsValidId(question.ImageId))
            {
                throw new InvalidQuizException($"У вопроса {questionNumber} неверный идентификатор изображения.");
            }

            EnsureQuestionIntegrity(question, questionNumber, choiceIds);
        }
    }

    private static void EnsureQuestionIntegrity(Question question, int questionNumber, HashSet<Guid> choiceIds)
    {
        if (question.Type != QuestionType.OpenText && question.OpenTextRule is not null)
        {
            throw new InvalidQuizException($"У вопроса {questionNumber} заданы настройки открытого ответа.");
        }

        switch (question.Type)
        {
            case QuestionType.SingleChoice:
                EnsureEmptyAcceptedAnswer(question, questionNumber);
                if (CountCorrectChoices(question, choiceIds) > 1)
                {
                    throw new InvalidQuizException($"У вопроса {questionNumber} больше одного верного варианта.");
                }

                EnsureEmptyMatches(question, questionNumber);
                break;
            case QuestionType.MultipleChoice:
                EnsureEmptyAcceptedAnswer(question, questionNumber);
                CountCorrectChoices(question, choiceIds);
                EnsureEmptyMatches(question, questionNumber);
                break;
            case QuestionType.OpenText:
                if (question.Choices.Count > 0)
                {
                    throw new InvalidQuizException($"У вопроса {questionNumber} есть варианты.");
                }

                EnsureOpenTextRule(question, questionNumber);
                break;
            case QuestionType.Order:
                EnsureEmptyAcceptedAnswer(question, questionNumber);
                if (CountCorrectChoices(question, choiceIds) > 0)
                {
                    throw new InvalidQuizException($"У вопроса {questionNumber} отмечен верный вариант.");
                }

                EnsureEmptyMatches(question, questionNumber);
                break;
            case QuestionType.Matching:
                EnsureEmptyAcceptedAnswer(question, questionNumber);
                if (CountCorrectChoices(question, choiceIds) > 0)
                {
                    throw new InvalidQuizException($"У вопроса {questionNumber} отмечен верный вариант.");
                }

                break;
            default:
                throw new InvalidQuizException($"У вопроса {questionNumber} неподдерживаемый тип «{question.Type}».");
        }
    }

    private static void EnsureOpenTextRule(Question question, int questionNumber)
    {
        if (question.OpenTextRule is not { } rule)
        {
            return;
        }

        if (!Enum.IsDefined(rule.Mode))
        {
            throw new InvalidQuizException($"У вопроса {questionNumber} неверный режим открытого ответа.");
        }

        if (rule.AdditionalAcceptedAnswers is { Count: > QuizLimits.MaxAdditionalAcceptedAnswers })
        {
            throw new InvalidQuizException($"У вопроса {questionNumber} слишком много дополнительных ответов.");
        }

        if (rule.NumericTolerance is < 0m)
        {
            throw new InvalidQuizException($"У вопроса {questionNumber} точность не может быть отрицательной.");
        }
    }

    private static void EnsureEmptyAcceptedAnswer(Question question, int questionNumber)
    {
        if (question.AcceptedAnswer.Length > 0)
        {
            throw new InvalidQuizException($"У вопроса {questionNumber} указан верный ответ.");
        }
    }

    private static int CountCorrectChoices(Question question, HashSet<Guid> choiceIds)
    {
        var correctCount = 0;
        foreach (var choice in question.Choices)
        {
            EnsureChoiceId(choice, choiceIds);
            if (choice.IsCorrect)
            {
                correctCount++;
            }
        }

        return correctCount;
    }

    private static void EnsureChoiceId(Choice choice, HashSet<Guid> choiceIds)
    {
        if (choice.Id == Guid.Empty)
        {
            throw new InvalidQuizException("Нужен идентификатор варианта.");
        }

        if (!choiceIds.Add(choice.Id))
        {
            throw new InvalidQuizException($"Повторяющийся идентификатор варианта «{choice.Id}».");
        }
    }

    private static void EnsureEmptyMatches(Question question, int questionNumber)
    {
        foreach (var choice in question.Choices)
        {
            if (choice.Match.Length > 0)
            {
                throw new InvalidQuizException($"У вопроса {questionNumber} указано соответствие.");
            }
        }
    }
}
