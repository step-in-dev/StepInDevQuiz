using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingAttemptService : ITypingAttemptService
{
    private readonly ITypingTextRepository _texts;
    private readonly ITypingAttemptRepository _attempts;
    private readonly ITypingRunRepository _runs;
    private readonly IBuiltInTypingTexts _builtIn;
    private readonly TimeProvider _timeProvider;

    public TypingAttemptService(
        ITypingTextRepository texts,
        ITypingAttemptRepository attempts,
        ITypingRunRepository runs,
        IBuiltInTypingTexts builtIn,
        TimeProvider timeProvider)
    {
        _texts = texts;
        _attempts = attempts;
        _runs = runs;
        _builtIn = builtIn;
        _timeProvider = timeProvider;
    }

    public async Task<TypingTakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalized = JoinCode.TryNormalize(code)
            ?? throw TypingTextNotFoundException.ForCode(code);

        if (normalized.Length == JoinCode.BuiltInLength)
        {
            return _builtIn.TryGetByCode(normalized, out _)
                ? new TypingTakingSettingsResponse(Practice: true, AllowHints: true)
                : throw TypingTextNotFoundException.ForCode(normalized);
        }

        var text = await _texts.GetByCode(normalized, cancellationToken)
            ?? throw TypingTextNotFoundException.ForCode(normalized);
        var isPractice = text.Mode == TypingMode.Practice;
        return new TypingTakingSettingsResponse(
            Practice: isPractice,
            AllowHints: isPractice || text.AllowHints);
    }

    public async Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = await RequireControlText(code, cancellationToken);
        EnsureReady(text);

        var fullName = QuizAttemptService.NormalizeFullName(request.FullName)
            ?? throw new QuizAttemptInvalidException("Укажите ФИО.");

        var openedAt = _timeProvider.GetUtcNow();
        var normalizedBody = TypingTextNormalizer.NormalizeSpaces(text.Body);
        var attempt = TypingAttempt.Open(
            text.Id,
            fullName,
            openedAt,
            totalChars: normalizedBody.Length,
            clientIpAddress: QuizAttemptService.NormalizeClientIpAddress(clientIpAddress));
        attempt.AssignRun((await _runs.EnsureActiveRun(text.Id, openedAt, cancellationToken)).Id);
        await _attempts.Add(attempt, cancellationToken);
        return new CreateAttemptResponse(attempt.Id, attempt.OpenedAt);
    }

    public async Task SaveProgress(
        string code,
        TypingProgressRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = await RequireControlText(code, cancellationToken);
        var attempt = await RequireAttemptForText(text.Id, request.AttemptId, cancellationToken);
        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException("Попытка уже отправлена.");
        }

        if (request.TotalChars <= 0 || request.TypedChars < 0 || request.TypedChars > request.TotalChars)
        {
            throw new QuizAttemptInvalidException("Некорректный прогресс печати.");
        }

        var now = _timeProvider.GetUtcNow();
        var normalizedIp = QuizAttemptService.NormalizeClientIpAddress(clientIpAddress);
        var saved = await _attempts.TryUpdateProgressIfOpened(
            attempt.Id,
            request.TypedChars,
            request.TotalChars,
            now,
            normalizedIp,
            cancellationToken);
        if (!saved)
        {
            throw new QuizAttemptConflictException("Попытка уже отправлена.");
        }
    }

    public async Task<TypingSubmitResponse> Submit(
        string code,
        TypingSubmitRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = await RequireControlText(code, cancellationToken);
        var attempt = await RequireAttemptForText(text.Id, request.AttemptId, cancellationToken);
        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException("Попытка уже отправлена.");
        }

        ValidateSubmitRequest(request);
        var submittedAt = _timeProvider.GetUtcNow();
        var normalizedIp = QuizAttemptService.NormalizeClientIpAddress(clientIpAddress);
        var weakChars = TypingAttempt.NormalizeWeakChars(request.WeakChars);
        attempt.Submit(new TypingAttemptSubmissionData(
            request.ElapsedMs,
            request.TotalKeystrokes,
            request.CorrectKeystrokes,
            request.ErrorCount,
            weakChars,
            submittedAt,
            normalizedIp));
        await _attempts.SaveChanges(cancellationToken);

        return new TypingSubmitResponse(
            attempt.Cpm!.Value,
            attempt.Accuracy!.Value,
            attempt.ErrorCount!.Value,
            attempt.ElapsedMs!.Value,
            weakChars);
    }

    public async Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        var rows = await _attempts.ListByTextId(typingTextId, runId, cancellationToken);
        return rows
            .Select(row => new TypingAttemptSummary(
                row.Id,
                row.FullName,
                row.Status,
                row.OpenedAt,
                row.SubmittedAt,
                row.ProgressUpdatedAt,
                row.TypedChars,
                row.TotalChars,
                row.ElapsedMs,
                row.ErrorCount,
                row.Cpm,
                row.Accuracy,
                row.WeakChars,
                row.ClientIpAddress,
                row.ClientHostName,
                row.RunId))
            .ToList();
    }

    public async Task RenameAttempt(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        var normalized = QuizAttemptService.NormalizeFullName(fullName)
            ?? throw new QuizAttemptInvalidException("Укажите ФИО.");
        var updated = await _attempts.TryUpdateFullName(attemptId, normalized, cancellationToken);
        if (!updated)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }
    }

    public async Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteById(attemptId, cancellationToken);

    public async Task<int> DeleteAttempts(
        IReadOnlyList<Guid> attemptIds,
        CancellationToken cancellationToken = default) =>
        await _attempts.DeleteByIds(AttemptIdList.NormalizeOrThrow(attemptIds), cancellationToken);

    public async Task DeleteByTextId(Guid typingTextId, CancellationToken cancellationToken = default) =>
        await _attempts.DeleteByTextId(typingTextId, cancellationToken);

    private async Task<TypingText> RequireControlText(string code, CancellationToken cancellationToken)
    {
        var normalized = JoinCode.TryNormalizeUserCode(code);
        if (normalized is null)
        {
            var maybeBuiltIn = JoinCode.TryNormalize(code);
            if (maybeBuiltIn is { Length: JoinCode.BuiltInLength } && _builtIn.TryGetByCode(maybeBuiltIn, out _))
            {
                throw new QuizAttemptInvalidException("Для встроенных текстов сбор результатов недоступен.");
            }

            throw TypingTextNotFoundException.ForCode(code);
        }

        var text = await _texts.GetByCode(normalized, cancellationToken)
            ?? throw TypingTextNotFoundException.ForCode(normalized);
        if (text.Mode != TypingMode.Control)
        {
            throw new QuizAttemptInvalidException("В режиме «Практика» результаты не собираются.");
        }

        return text;
    }

    private async Task<TypingAttempt> RequireAttemptForText(
        Guid typingTextId,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        if (attemptId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }

        var attempt = await _attempts.GetById(attemptId, cancellationToken)
            ?? throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        if (attempt.TypingTextId != typingTextId)
        {
            throw new QuizAttemptInvalidException("Попытка относится к другому тексту.");
        }

        return attempt;
    }

    private static void EnsureReady(TypingText text)
    {
        var readiness = TypingReadiness.Check(text);
        if (!readiness.IsReady)
        {
            throw new TypingTextNotReadyException(
                "Текст ещё не готов к прохождению.",
                readiness.Issues);
        }
    }

    private static void ValidateSubmitRequest(TypingSubmitRequest request)
    {
        if (request.ElapsedMs < 0 || request.ElapsedMs > TypingAttempt.MaxElapsedMs)
        {
            throw new QuizAttemptInvalidException("Некорректное время прохождения.");
        }

        if (request.CorrectKeystrokes < 0
            || request.TotalKeystrokes < request.CorrectKeystrokes
            || request.ErrorCount < 0)
        {
            throw new QuizAttemptInvalidException("Некорректные показатели печати.");
        }
    }
}
