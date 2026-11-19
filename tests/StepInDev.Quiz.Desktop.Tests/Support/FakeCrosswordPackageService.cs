using StepInDev.Quiz.Application.Crosswords;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeCrosswordPackageService : ICrosswordPackageService
{
    public CrosswordPackageDocument? LastRead { get; private set; }

    public Task<byte[]> Export(
        IReadOnlyList<Guid> crosswordIds,
        IReadOnlyList<string> folderNames,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Array.Empty<byte>());

    public CrosswordPackageDocument Read(Stream packageStream)
    {
        ArgumentNullException.ThrowIfNull(packageStream);
        LastRead = new CrosswordPackageDocument(
            CrosswordPackageService.FormatId,
            CrosswordPackageService.FormatVersion,
            DateTimeOffset.UtcNow,
            [],
            []);
        return LastRead;
    }

    public Task<CrosswordPackageImportResult> Import(
        CrosswordPackageDocument document,
        CrosswordPackageImportSelection selection,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selection);
        return Task.FromResult(new CrosswordPackageImportResult([], []));
    }
}
