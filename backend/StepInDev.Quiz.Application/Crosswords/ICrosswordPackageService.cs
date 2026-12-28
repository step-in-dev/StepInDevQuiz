namespace StepInDev.Quiz.Application.Crosswords;

public interface ICrosswordPackageService
{
    Task<byte[]> Export(
        IReadOnlyList<Guid> crosswordIds,
        IReadOnlyList<string> folderNames,
        CancellationToken cancellationToken = default);

    CrosswordPackageDocument Read(Stream packageStream);

    Task<PackageImportAnalysis> AnalyzeImport(
        CrosswordPackageDocument document,
        CancellationToken cancellationToken = default);

    Task<CrosswordPackageImportResult> Import(
        CrosswordPackageDocument document,
        CrosswordPackageImportSelection selection,
        CancellationToken cancellationToken = default);
}
