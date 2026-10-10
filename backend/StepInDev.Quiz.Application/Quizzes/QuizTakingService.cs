using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizTakingService : IQuizTakingService
{
    public const int StudentDocumentFormatVersion = 1;
    public const int StudentDocumentVersion = 1;
    public const string SingleChoiceType = "single-choice";
    public const string MultipleChoiceType = "multiple-choice";
    public const string OpenTextType = "open-text";
    public const string OrderType = "order";
    public const string MatchingType = "matching";
    public const string UntitledTitle = "Без названия";

    private readonly IQuizRepository _repository;

    public QuizTakingService(IQuizRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default)
    {
        var summaries = await _repository.ListSummaries(cancellationToken);
        var ready = new List<QuizSummary>(summaries.Count);
        foreach (var summary in summaries)
        {
            var quiz = await _repository.GetById(summary.Id, cancellationToken);
            if (quiz is not null && quiz.IsReady())
            {
                ready.Add(summary);
            }
        }

        return ready;
    }

    public async Task<StudentTestDocument> GetStudentDocument(Guid id, CancellationToken cancellationToken = default)
    {
        var quiz = await LoadQuiz(id, cancellationToken);
        EnsureReady(quiz);

        return new StudentTestDocument(
            StudentDocumentFormatVersion,
            quiz.Id.ToString(),
            StudentDocumentVersion,
            StudentTitle(quiz.Title),
            quiz.Questions.OrderBy(question => question.Order).Select(ToStudentQuestion).ToList());
    }

    public async Task<QuizGrade> Grade(Guid id, QuizSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);

        var quiz = await LoadQuiz(id, cancellationToken);
        EnsureReady(quiz);

        var answersByQuestionId = new Dictionary<Guid, SubmittedAnswer>();
        foreach (var answer in submission.Answers ?? [])
        {
            if (answer.QuestionId == Guid.Empty)
            {
                continue;
            }

            answersByQuestionId[answer.QuestionId] = answer;
        }

        var questions = quiz.Questions.OrderBy(question => question.Order).ToList();
        var grades = new List<QuestionGrade>(questions.Count);
        var correct = 0;
        foreach (var question in questions)
        {
            answersByQuestionId.TryGetValue(question.Id, out var answer);
            var isCorrect = GradeQuestion(question, answer);
            if (isCorrect)
            {
                correct++;
            }

            grades.Add(new QuestionGrade(question.Id, isCorrect));
        }

        return new QuizGrade(correct, questions.Count, grades);
    }

    private async Task<QuizAggregate> LoadQuiz(Guid id, CancellationToken cancellationToken)
    {
        return await _repository.GetById(id, cancellationToken)
            ?? throw new QuizNotFoundException(id);
    }

    private static void EnsureReady(QuizAggregate quiz)
    {
        var issues = quiz.EvaluateReadiness();
        if (issues.Count > 0)
        {
            throw new QuizNotReadyException(quiz.Id, issues);
        }
    }

    private static string StudentTitle(string title)
    {
        return string.IsNullOrWhiteSpace(title) ? UntitledTitle : title;
    }

    private static StudentQuestion ToStudentQuestion(Question question)
    {
        return new StudentQuestion(
            question.Id.ToString(),
            question.Prompt,
            ToStudentType(question.Type),
            ToStudentChoices(question),
            ToStudentTerms(question));
    }

    private static List<string> ToStudentTerms(Question question)
    {
        if (question.Type != QuestionType.Matching)
        {
            return [];
        }

        return question.Choices
            .OrderBy(choice => choice.Order)
            .Select(choice => choice.Text)
            .ToList();
    }

    private static List<StudentChoice> ToStudentChoices(Question question)
    {
        var choices = question.Choices
            .OrderBy(choice => choice.Order)
            .Select(choice => new StudentChoice(
                choice.Id.ToString(),
                question.Type == QuestionType.Matching ? choice.Match : choice.Text))
            .ToList();

        if (question.Type is not (QuestionType.Order or QuestionType.Matching))
        {
            return choices;
        }

        Shuffle(choices);
        if (choices.Select(choice => choice.Id).SequenceEqual(
                question.Choices.OrderBy(choice => choice.Order).Select(choice => choice.Id.ToString())))
        {
            (choices[0], choices[1]) = (choices[1], choices[0]);
        }

        return choices;
    }

    private static void Shuffle(List<StudentChoice> choices)
    {
        for (var index = choices.Count - 1; index > 0; index--)
        {
            var swapIndex = Random.Shared.Next(index + 1);
            (choices[index], choices[swapIndex]) = (choices[swapIndex], choices[index]);
        }
    }

    private static string ToStudentType(QuestionType type)
    {
        return type switch
        {
            QuestionType.SingleChoice => SingleChoiceType,
            QuestionType.MultipleChoice => MultipleChoiceType,
            QuestionType.OpenText => OpenTextType,
            QuestionType.Order => OrderType,
            QuestionType.Matching => MatchingType,
            _ => throw new InvalidQuizException($"Неподдерживаемый тип вопроса «{type}».")
        };
    }

    private static bool GradeQuestion(Question question, SubmittedAnswer? answer)
    {
        return question.Type switch
        {
            QuestionType.SingleChoice => GradeSingleChoice(question, answer),
            QuestionType.MultipleChoice => GradeMultipleChoice(question, answer),
            QuestionType.OpenText => GradeOpenText(question, answer),
            QuestionType.Order or QuestionType.Matching => GradeOrder(question, answer),
            _ => false
        };
    }

    private static bool GradeSingleChoice(Question question, SubmittedAnswer? answer)
    {
        if (answer?.ChoiceIds is not { Count: 1 })
        {
            return false;
        }

        var selectedId = answer.ChoiceIds[0];
        foreach (var choice in question.Choices)
        {
            if (choice.Id == selectedId)
            {
                return choice.IsCorrect;
            }
        }

        return false;
    }

    private static bool GradeMultipleChoice(Question question, SubmittedAnswer? answer)
    {
        var selected = (answer?.ChoiceIds ?? []).ToHashSet();
        var correct = question.Choices.Where(choice => choice.IsCorrect).Select(choice => choice.Id).ToHashSet();
        return selected.SetEquals(correct);
    }

    private static bool GradeOpenText(Question question, SubmittedAnswer? answer)
    {
        var submitted = (answer?.Text ?? string.Empty).Trim();
        var accepted = question.AcceptedAnswer.Trim();
        return string.Equals(submitted, accepted, StringComparison.OrdinalIgnoreCase);
    }

    private static bool GradeOrder(Question question, SubmittedAnswer? answer)
    {
        var submitted = answer?.ChoiceIds;
        if (submitted is null)
        {
            return false;
        }

        var expected = question.Choices.OrderBy(choice => choice.Order).Select(choice => choice.Id);
        return submitted.SequenceEqual(expected);
    }
}
