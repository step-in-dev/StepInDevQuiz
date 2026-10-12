using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizTakingService : IQuizTakingService
{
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

    public async Task<bool> ExistsByCode(string code, CancellationToken cancellationToken = default)
    {
        var normalized = QuizCode.TryNormalize(code);
        if (normalized is null)
        {
            return false;
        }

        return await _repository.IsCodeTaken(normalized, exceptQuizId: null, cancellationToken);
    }

    public async Task<StudentTestDocument> GetStudentDocument(string code, CancellationToken cancellationToken = default)
    {
        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);

        var canonical = StudentContent.BuildCanonicalQuestions(quiz);
        return new StudentTestDocument(
            quiz.Id.ToString(),
            StudentContentRevision.Compute(canonical),
            StudentTitle(quiz.Title),
            StudentContent.ForDelivery(canonical, quiz));
    }

    public async Task<QuizGrade> Grade(string code, QuizSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);

        var quiz = await LoadQuiz(code, cancellationToken);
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

    private async Task<QuizAggregate> LoadQuiz(string code, CancellationToken cancellationToken)
    {
        var normalized = QuizCode.TryNormalize(code)
            ?? throw QuizNotFoundException.ForCode(code);

        return await _repository.GetByCode(normalized, cancellationToken)
            ?? throw QuizNotFoundException.ForCode(normalized);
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
