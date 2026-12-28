namespace StepInDev.Quiz.Application;

public enum PackageImportMatchStatus
{
    New = 0,
    Identical = 1,
    Changed = 2
}

public enum PackageImportAction
{
    Add = 0,
    AddCopy = 1,
    Overwrite = 2
}

public sealed record PackageImportEntryAnalysis(
    int Index,
    PackageImportMatchStatus Status,
    Guid? OverwriteTargetId = null,
    bool TargetHasAttempts = false);

public sealed record PackageImportAnalysis(
    IReadOnlyList<PackageImportEntryAnalysis> Entries,
    IReadOnlySet<string> ExistingFolderNames);

public sealed record PackageImportItemChoice(
    int Index,
    PackageImportAction Action = PackageImportAction.Add,
    Guid? OverwriteTargetId = null);
