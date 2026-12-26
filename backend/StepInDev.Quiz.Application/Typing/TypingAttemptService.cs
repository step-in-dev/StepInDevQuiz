using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingAttemptService : ITypingAttemptService
{
    private const string PracticeDisallowedMessage = "В режиме «Практика» результаты не собираются.";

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
                ? new TypingTakingSettingsResponse(Practice: true)
                : throw TypingTextNotFoundException.ForCode(normalized);
        }

        var text = await _texts.GetByCode(normalized, cancellationToken)
            ?? throw TypingTextNotFoundException.ForCode(normalized);
        return new TypingTakingSettingsResponse(Practice: text.Mode == TypingMode.Practice);
    }

    public async Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = await RequireControlText(code, cancellationToken);
        TypingTextChecks.EnsureReady(text);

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

    public async Task<bool> SaveProgress(
        string code,
        TypingProgressRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = await RequireControlText(code, cancellationToken);
        var attempt = await TypingTextChecks.RequireAttemptForText(
            _attempts,
            text.Id,
            request.AttemptId,
            cancellationToken);
        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException();
        }

        var (_, maxAllowedChars) = ResolveAllowedCharRange(text, attempt);
        if (request.TotalChars <= 0
            || request.TotalChars > maxAllowedChars
            || request.TypedChars < 0
            || request.TypedChars > request.TotalChars)
        {
            throw new QuizAttemptInvalidException("Некорректный прогресс печати.");
        }

        var effectiveTotal = Math.Max(attempt.TotalChars ?? 0, request.TotalChars);
        var now = _timeProvider.GetUtcNow();
        var normalizedIp = QuizAttemptService.NormalizeClientIpAddress(clientIpAddress);
        var ipChanged = !string.Equals(attempt.ClientIpAddress, normalizedIp, StringComparison.Ordinal);
        var needsHostNameResolution = normalizedIp is not null
            && (attempt.ClientHostName is null || ipChanged);
        attempt.SaveProgress(request.TypedChars, effectiveTotal, now, normalizedIp);
        var saved = await _attempts.TryUpdateProgressIfOpened(
            attempt.Id,
            attempt.TypedChars!.Value,
            effectiveTotal,
            now,
            normalizedIp,
            cancellationToken);
        if (!saved)
        {
            var current = await _attempts.GetById(attempt.Id, cancellationToken)
                ?? throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
            if (current.Status == QuizAttemptStatus.Submitted)
            {
                throw new QuizAttemptConflictException();
            }

            return false;
        }

        return needsHostNameResolution;
    }

    public async Task<TypingSubmitResponse> Submit(
        string code,
        TypingSubmitRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.AttemptId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }

        // Allow completing an already-opened attempt even if the teacher switched
        // the text from Control to Practice mid-attempt.
        var text = await RequireCustomText(code, cancellationToken);
        ValidateSubmitRequest(request);
        var submittedAt = _timeProvider.GetUtcNow();
        var normalizedIp = QuizAttemptService.NormalizeClientIpAddress(clientIpAddress);
        var clampedElapsedMs = Math.Min(request.ElapsedMs, TypingAttempt.MaxElapsedMs);
        var submissionData = new TypingAttemptSubmissionData(
            clampedElapsedMs,
            request.TotalKeystrokes,
            request.CorrectKeystrokes,
            request.ErrorCount,
            request.WeakChars,
            submittedAt,
            normalizedIp);

        var existingResponse = await TrySubmitExistingAsync(text, request.AttemptId, submissionData, cancellationToken);
        if (existingResponse is not null)
        {
            return existingResponse;
        }

        return await RecreateAndSubmitAsync(text, request, submissionData, cancellationToken);
    }

    private async Task<TypingSubmitResponse?> TrySubmitExistingAsync(
        TypingText text,
        Guid attemptId,
        TypingAttemptSubmissionData submissionData,
        CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetById(attemptId, cancellationToken);
        if (attempt is null)
        {
            return null;
        }

        if (attempt.TypingTextId != text.Id)
        {
            throw new QuizAttemptInvalidException("Попытка относится к другому тексту.");
        }

        if (attempt.Status == QuizAttemptStatus.Submitted)
        {
            throw new QuizAttemptConflictException();
        }

        var (minAllowedChars, maxAllowedChars) = ResolveAllowedCharRange(text, attempt);
        if (submissionData.CorrectKeystrokes < minAllowedChars
            || submissionData.CorrectKeystrokes > maxAllowedChars)
        {
            throw new QuizAttemptInvalidException("Некорректные показатели печати.");
        }

        var weakChars = attempt.Submit(submissionData);
        var saved = await _attempts.TrySubmitIfOpened(attempt, cancellationToken);
        if (!saved)
        {
            var current = await _attempts.GetById(attemptId, cancellationToken);
            if (current is null)
            {
                return null;
            }

            throw new QuizAttemptConflictException();
        }

        return ToSubmitResponse(attempt, weakChars);
    }

    private async Task<TypingSubmitResponse> RecreateAndSubmitAsync(
        TypingText text,
        TypingSubmitRequest request,
        TypingAttemptSubmissionData submissionData,
        CancellationToken cancellationToken)
    {
        if (text.Mode != TypingMode.Control)
        {
            throw new QuizAttemptInvalidException(PracticeDisallowedMessage);
        }

        // Attempt was deleted while the student was typing: recreate and submit
        // with the same id when FullName is available so the result is not lost.
        var fullName = QuizAttemptService.NormalizeFullName(request.FullName)
            ?? throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        var (minAllowedChars, maxAllowedChars) = ResolveAllowedCharRange(text, attempt: null);
        if (submissionData.CorrectKeystrokes < minAllowedChars
            || submissionData.CorrectKeystrokes > maxAllowedChars)
        {
            throw new QuizAttemptInvalidException("Некорректные показатели печати.");
        }

        var bodyLength = TypingTextNormalizer.NormalizeSpaces(text.Body).Length;
        var recreated = TypingAttempt.Open(
            text.Id,
            fullName,
            submissionData.Timestamp,
            totalChars: bodyLength > 0 ? bodyLength : null,
            id: request.AttemptId,
            clientIpAddress: submissionData.ClientIpAddress);
        recreated.AssignRun((await _runs.EnsureActiveRun(text.Id, submissionData.Timestamp, cancellationToken)).Id);
        var recreatedWeakChars = recreated.Submit(submissionData);
        await _attempts.Add(recreated, cancellationToken);
        return ToSubmitResponse(recreated, recreatedWeakChars);
    }

    public Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default) =>
        _attempts.ListByTextId(typingTextId, runId, cancellationToken);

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

    private async Task<TypingText> RequireCustomText(string code, CancellationToken cancellationToken)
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

        return await _texts.GetByCode(normalized, cancellationToken)
            ?? throw TypingTextNotFoundException.ForCode(normalized);
    }

    private async Task<TypingText> RequireControlText(string code, CancellationToken cancellationToken)
    {
        var text = await RequireCustomText(code, cancellationToken);
        if (text.Mode != TypingMode.Control)
        {
            throw new QuizAttemptInvalidException(PracticeDisallowedMessage);
        }

        return text;
    }

    private static TypingSubmitResponse ToSubmitResponse(
        TypingAttempt attempt,
        IReadOnlyList<string> weakChars) =>
        new(
            attempt.Cpm!.Value,
            attempt.Accuracy!.Value,
            attempt.ErrorCount!.Value,
            attempt.ElapsedMs!.Value,
            weakChars);

    private static void ValidateSubmitRequest(TypingSubmitRequest request)
    {
        if (request.ElapsedMs < 0)
        {
            throw new QuizAttemptInvalidException("Некорректное время прохождения.");
        }

        if (request.CorrectKeystrokes is <= 0 or > TypingLimits.MaxBodyLength
            || request.ErrorCount is < 0 or > TypingAttempt.MaxKeystrokes
            || request.TotalKeystrokes is <= 0 or > TypingAttempt.MaxKeystrokes
            || request.TotalKeystrokes != (long)request.CorrectKeystrokes + request.ErrorCount)
        {
            throw new QuizAttemptInvalidException("Некорректные показатели печати.");
        }
    }

    private static (int Min, int Max) ResolveAllowedCharRange(TypingText text, TypingAttempt? attempt)
    {
        var currentBodyLength = TypingTextNormalizer.NormalizeSpaces(text.Body).Length;
        if (attempt?.TotalChars is int stored && stored > 0)
        {
            var min = currentBodyLength > 0 ? Math.Min(stored, currentBodyLength) : stored;
            var max = Math.Min(Math.Max(stored, currentBodyLength), TypingLimits.MaxBodyLength);
            return (min, max);
        }

        var fallbackMax = currentBodyLength > 0
            ? Math.Min(currentBodyLength, TypingLimits.MaxBodyLength)
            : TypingLimits.MaxBodyLength;
        var fallbackMin = currentBodyLength > 0 ? fallbackMax : 1;
        return (fallbackMin, fallbackMax);
    }
}
