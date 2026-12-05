namespace StepInDev.Quiz.Domain.Quizzes;

public static class QuizReadiness
{
    public static IReadOnlyList<QuizIssue> Evaluate(IReadOnlyList<Question> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);

        var issues = new List<QuizIssue>();
        if (questions.Count == 0)
        {
            issues.Add(new QuizIssue(null, null, "В тесте нет вопросов."));
            return issues;
        }

        for (var index = 0; index < questions.Count; index++)
        {
            AddQuestionIssues(questions[index], index + 1, issues);
        }

        return issues;
    }

    public static bool IsReady(IReadOnlyList<Question> questions) => Evaluate(questions).Count == 0;

    private static void AddQuestionIssues(Question question, int questionNumber, List<QuizIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(question.Prompt))
        {
            issues.Add(Issue(question, questionNumber, $"У вопроса {questionNumber} пустая формулировка."));
        }

        switch (question.Type)
        {
            case QuestionType.SingleChoice:
                AddChoiceQuestionIssues(question, questionNumber, issues, requireExactlyOneCorrect: true);
                break;
            case QuestionType.MultipleChoice:
                AddChoiceQuestionIssues(question, questionNumber, issues, requireExactlyOneCorrect: false);
                break;
            case QuestionType.OpenText:
                AddOpenTextIssues(question, questionNumber, issues);
                break;
            case QuestionType.Order:
                if (question.Choices.Count < QuizLimits.MinOrderSteps)
                {
                    issues.Add(Issue(
                        question,
                        questionNumber,
                        $"Вопрос {questionNumber} должен содержать не меньше {QuizLimits.MinOrderSteps} шагов."));
                }

                AddEmptyChoiceTextIssues(question, questionNumber, issues, "шага");
                break;
            case QuestionType.Matching:
                if (question.Choices.Count < QuizLimits.MinMatchingPairs)
                {
                    issues.Add(Issue(
                        question,
                        questionNumber,
                        $"Вопрос {questionNumber} должен содержать не меньше {QuizLimits.MinMatchingPairs} пар."));
                }
                else if (question.Choices.Count > QuizLimits.MaxMatchingPairs)
                {
                    issues.Add(Issue(
                        question,
                        questionNumber,
                        $"Вопрос {questionNumber} должен содержать не больше {QuizLimits.MaxMatchingPairs} пар."));
                }

                foreach (var choice in question.Choices)
                {
                    if (string.IsNullOrWhiteSpace(choice.Text))
                    {
                        issues.Add(Issue(
                            question,
                            questionNumber,
                            $"У пары вопроса {questionNumber} нет термина."));
                    }

                    if (string.IsNullOrWhiteSpace(choice.Match))
                    {
                        issues.Add(Issue(
                            question,
                            questionNumber,
                            $"У пары вопроса {questionNumber} нет значения."));
                    }
                }

                break;
        }
    }

    private static void AddOpenTextIssues(Question question, int questionNumber, List<QuizIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(question.AcceptedAnswer))
        {
            issues.Add(Issue(question, questionNumber, $"У вопроса {questionNumber} не указан верный ответ."));
        }

        var extras = question.OpenTextRule?.AdditionalAcceptedAnswers;
        if (extras is not null && extras.Any(string.IsNullOrWhiteSpace))
        {
            issues.Add(Issue(
                question,
                questionNumber,
                $"У вопроса {questionNumber} есть пустой дополнительный ответ."));
        }

        if (question.OpenTextRule?.Mode != OpenTextMode.Numeric)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(question.AcceptedAnswer)
            && !OpenTextMatcher.TryParseNumber(question.AcceptedAnswer, out _))
        {
            issues.Add(Issue(
                question,
                questionNumber,
                $"У вопроса {questionNumber} верный ответ должен быть числом."));
        }

        if (extras is not null
            && extras.Any(extra => !string.IsNullOrWhiteSpace(extra) && !OpenTextMatcher.TryParseNumber(extra, out _)))
        {
            issues.Add(Issue(
                question,
                questionNumber,
                $"У вопроса {questionNumber} дополнительный ответ должен быть числом."));
        }
    }

    private static void AddChoiceQuestionIssues(
        Question question,
        int questionNumber,
        List<QuizIssue> issues,
        bool requireExactlyOneCorrect)
    {
        if (question.Choices.Count < 2)
        {
            issues.Add(Issue(
                question,
                questionNumber,
                $"У вопроса {questionNumber} должно быть не меньше 2 вариантов."));
        }

        AddEmptyChoiceTextIssues(question, questionNumber, issues, "варианта");

        var correctCount = question.Choices.Count(choice => choice.IsCorrect);
        if (requireExactlyOneCorrect)
        {
            if (correctCount != 1)
            {
                issues.Add(Issue(
                    question,
                    questionNumber,
                    $"У вопроса {questionNumber} должен быть ровно один верный вариант."));
            }
        }
        else if (correctCount < 1)
        {
            issues.Add(Issue(
                question,
                questionNumber,
                $"У вопроса {questionNumber} не отмечен верный вариант."));
        }
    }

    private static void AddEmptyChoiceTextIssues(
        Question question,
        int questionNumber,
        List<QuizIssue> issues,
        string itemLabel)
    {
        foreach (var choice in question.Choices.Where(choice => string.IsNullOrWhiteSpace(choice.Text)))
        {
            issues.Add(Issue(
                question,
                questionNumber,
                $"У вопроса {questionNumber} пустой текст {itemLabel}."));
        }
    }

    private static QuizIssue Issue(Question question, int questionNumber, string message) =>
        new(question.Id, questionNumber, message);
}
