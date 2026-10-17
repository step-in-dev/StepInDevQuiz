using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizAttemptService : IQuizAttemptService
{
    internal static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IQuizRepository _quizzes;
    private readonly IQuizAttemptRepository _attempts;
    private readonly ITakingPreferencesStore _takingPreferences;
    private readonly TimeProvider _timeProvider;

    public QuizAttemptService(
        IQuizRepository quizzes,
        IQuizAttemptRepository attempts,
        ITakingPreferencesStore takingPreferences,
        TimeProvider timeProvider)
    {
        _quizzes = quizzes;
        _attempts = attempts;
        _takingPreferences = takingPreferences;
        _timeProvider = timeProvider;
    }

    public async Task<TakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default)
    {
        var quiz = await LoadQuiz(code, cancellationToken);
        var settings = await ResolveSettings(quiz, cancellationToken);
        return new TakingSettingsResponse(settings.CollectStudentInfo);
    }

    public async Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quiz = await LoadQuiz(code, cancellationToken);
        EnsureReady(quiz);

        var settings = await ResolveSettings(quiz, cancellationToken);
        if (!settings.CollectStudentInfo)
        {
            throw new QuizAttemptInvalidException("Сбор сведений об ученике для этого теста выключен.");
        }

        var fullName = (request.FullName ?? string.Empty).Trim();
        if (fullName.Length == 0)
        {
            throw new QuizAttemptInvalidException("Укажите ФИО.");
        }

        if (fullName.Length > QuizAttemptLimits.FullNameMaxLength)
        {
            throw new QuizAttemptInvalidException(
                $"ФИО не длиннее {QuizAttemptLimits.FullNameMaxLength} символов.");
        }

        var attempt = QuizAttempt.Open(quiz.Id, fullName, _timeProvider.GetUtcNow());
        await _attempts.Add(attempt, cancellationToken);
        return new CreateAttemptResponse(attempt.Id, attempt.OpenedAt);
    }

    public async Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        var attempts = await _attempts.ListByQuizId(quizId, cancellationToken);
        return attempts
            .Select(attempt => new QuizAttemptSummary(
                attempt.Id,
                attempt.FullName,
                attempt.Status,
                attempt.OpenedAt,
                attempt.SubmittedAt,
                attempt.Correct,
                attempt.Total))
            .ToList();
    }

    public async Task<QuizAttemptDetail> GetDetail(
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");

        return new QuizAttemptDetail(
            attempt.Id,
            attempt.AnswersJson,
            attempt.GradeJson,
            attempt.QuizSnapshotJson);
    }

    internal async Task EnsureOpenAttempt(
        QuizAggregate quiz,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");

        if (attempt.QuizId != quiz.Id)
        {
            throw new QuizAttemptInvalidException("Попытка относится к другому тесту.");
        }

        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException();
        }
    }

    internal async Task CompleteAttempt(
        QuizAggregate quiz,
        Guid attemptId,
        QuizSubmission submission,
        QuizGrade grade,
        CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");

        if (attempt.QuizId != quiz.Id)
        {
            throw new QuizAttemptInvalidException("Попытка относится к другому тесту.");
        }

        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException();
        }

        var answersJson = JsonSerializer.Serialize(submission, SnapshotJsonOptions);
        var gradeJson = JsonSerializer.Serialize(grade, SnapshotJsonOptions);
        var snapshotJson = JsonSerializer.Serialize(QuizSnapshotBuilder.FromQuiz(quiz), SnapshotJsonOptions);

        attempt.Submit(
            grade.Correct,
            grade.Total,
            answersJson,
            gradeJson,
            snapshotJson,
            _timeProvider.GetUtcNow());
        await _attempts.SaveChanges(cancellationToken);
    }

    internal async Task<TakingSettings> ResolveSettings(
        QuizAggregate quiz,
        CancellationToken cancellationToken)
    {
        var global = await _takingPreferences.Load(cancellationToken);
        return TakingSettings.Resolve(quiz, global);
    }

    private async Task<QuizAggregate> LoadQuiz(string code, CancellationToken cancellationToken)
    {
        var normalized = QuizCode.TryNormalize(code)
            ?? throw QuizNotFoundException.ForCode(code);

        return await _quizzes.GetByCode(normalized, cancellationToken)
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
}
