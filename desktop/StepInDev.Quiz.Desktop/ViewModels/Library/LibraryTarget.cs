namespace StepInDev.Quiz.Desktop.ViewModels;

public enum LibraryTargetKind
{
    None,
    CustomItem,
    Folder,
    DateGroup,
    BuiltInItem,
    WorkspacePanel
}

/// <summary>
/// ID/key-based selectable target across the custom tree, built-in tree, and workspace panel tile.
/// </summary>
public readonly record struct LibraryTarget(
    LibraryTargetKind Kind,
    Guid? Id = null,
    string? Key = null,
    LibraryDateBucket? DateBucket = null)
{
    public static LibraryTarget None => default;

    public static LibraryTarget CustomItem(Guid id) =>
        new(LibraryTargetKind.CustomItem, Id: id);

    public static LibraryTarget Folder(Guid id) =>
        new(LibraryTargetKind.Folder, Id: id);

    public static LibraryTarget DateGroup(LibraryDateBucket bucket) =>
        new(LibraryTargetKind.DateGroup, DateBucket: bucket);

    public static LibraryTarget BuiltInItem(string id) =>
        new(LibraryTargetKind.BuiltInItem, Key: id);

    public static LibraryTarget WorkspacePanel(string key) =>
        new(LibraryTargetKind.WorkspacePanel, Key: key);

    public bool SwitchesRightPane => Kind is
        LibraryTargetKind.CustomItem or
        LibraryTargetKind.BuiltInItem or
        LibraryTargetKind.WorkspacePanel;

    public bool IsCustomTreeTarget => Kind is
        LibraryTargetKind.CustomItem or
        LibraryTargetKind.Folder or
        LibraryTargetKind.DateGroup;

    public static LibraryTarget FromCustomNode(ViewModelBase? node) => node switch
    {
        LibraryItemNodeViewModel item => CustomItem(item.Id),
        LibraryFolderNodeViewModel folder => Folder(folder.Id),
        LibraryDateGroupNodeViewModel group => DateGroup(group.Bucket),
        _ => None
    };
}
