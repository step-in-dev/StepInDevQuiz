using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class TypingTextService : ITypingTextService
{
    private readonly ITypingTextRepository _repository;
    private readonly IBuiltInTypingTexts _builtIn;
    private readonly TimeProvider _timeProvider;
    private readonly IJoinCodeService _joinCodes;

    public TypingTextService(
        ITypingTextRepository repository,
        IBuiltInTypingTexts builtIn,
        TimeProvider timeProvider,
        IJoinCodeService joinCodes)
    {
        _repository = repository;
        _builtIn = builtIn;
        _timeProvider = timeProvider;
        _joinCodes = joinCodes;
    }

    public async Task<Guid> Create(
        string title,
        TypingLanguage language,
        string body,
        Guid? folderId,
        CancellationToken cancellationToken = default)
    {
        await EnsureFolderExists(folderId, cancellationToken);
        var code = await _joinCodes.GenerateUnique(cancellationToken);
        var text = TypingText.Create(title, language, body, folderId, _timeProvider, code);
        await _repository.Add(text, cancellationToken);
        return text.Id;
    }

    public async Task Update(
        Guid id,
        string title,
        TypingLanguage language,
        string body,
        TypingMode mode = TypingMode.Practice,
        bool allowHints = false,
        CancellationToken cancellationToken = default)
    {
        var text = await RequireText(id, cancellationToken);
        text.Update(title, language, body, _timeProvider.GetUtcNow(), mode, allowHints);
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task<Guid> DuplicateBuiltIn(
        string builtInId,
        Guid? folderId,
        CancellationToken cancellationToken = default)
    {
        if (!_builtIn.TryGetById(builtInId, out var builtIn))
        {
            throw new TypingTextNotFoundException($"Встроенный текст «{builtInId}» не найден.");
        }

        return await Create(builtIn.Title, builtIn.Language, builtIn.Body, folderId, cancellationToken);
    }

    public async Task<TypingTextDetails> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var text = await RequireText(id, cancellationToken);
        return ToDetails(text);
    }

    public Task<IReadOnlyList<TypingTextLibraryEntry>> ListLibrary(
        CancellationToken cancellationToken = default) =>
        _repository.ListLibrary(cancellationToken);

    public async Task Rename(Guid id, string title, CancellationToken cancellationToken = default)
    {
        var text = await RequireText(id, cancellationToken);
        text.Rename(title, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task MoveToFolder(
        Guid textId,
        Guid? folderId,
        CancellationToken cancellationToken = default)
    {
        await EnsureFolderExists(folderId, cancellationToken);
        var text = await RequireText(textId, cancellationToken);
        text.MoveToFolder(folderId, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var text = await RequireText(id, cancellationToken);
        await _repository.Remove(text, cancellationToken);
    }

    public async Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default)
    {
        var text = await RequireText(id, cancellationToken);
        var code = await _joinCodes.GenerateUnique(cancellationToken);
        text.SetCode(code, _timeProvider.GetUtcNow());
        await _repository.SaveChanges(cancellationToken);
        return text.Code;
    }

    private async Task<TypingText> RequireText(Guid id, CancellationToken cancellationToken) =>
        await _repository.GetById(id, cancellationToken)
        ?? throw new TypingTextNotFoundException(id);

    private async Task EnsureFolderExists(Guid? folderId, CancellationToken cancellationToken)
    {
        if (folderId is not Guid id)
        {
            return;
        }

        _ = await _repository.GetFolderById(id, cancellationToken)
            ?? throw new TypingFolderNotFoundException(id);
    }

    private static TypingTextDetails ToDetails(TypingText text) =>
        new(
            text.Id,
            text.Title,
            text.Language,
            text.Body,
            text.Code,
            text.FolderId,
            text.CreatedAt,
            text.UpdatedAt,
            text.Mode,
            text.AllowHints);
}
