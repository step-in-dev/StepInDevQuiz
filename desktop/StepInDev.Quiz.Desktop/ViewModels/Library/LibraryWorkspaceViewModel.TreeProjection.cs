using System.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryWorkspaceViewModel
{
    public async Task LoadAsync()
    {
        try
        {
            await LoadWorkspacePreferencesAsync();
            await RebuildTreeAsync(selectTarget: OpenedTarget);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private async Task LoadWorkspacePreferencesAsync()
    {
        try
        {
            var preferences = await _preferences.LoadAsync();
            Shell.ApplyLoadedTreePaneWidthIfUnset(preferences);
            _tree.CollapsedFolderIds = [.. ReadCollapsedFolderIds(preferences)];
            _preferences.RunWithoutSortSave(() => SortOrder = ReadSortOrder(preferences));
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    protected Task ReprojectKeepingSelectionAsync() =>
        ApplyTreeProjectionAsync(expandSelectedParent: false, revealTarget: false);

    public void UpdateItemTitleAndReorder(Guid itemId, string title)
    {
        var node = FindItemNode(itemId);
        if (node is null)
        {
            return;
        }

        node.UpdateTitle(title);
        OnItemTitleUpdated(node);
        // Date orders keep the row in place while the title is being typed.
        if (SortOrder == LibrarySortOrder.Title)
        {
            ReorderItemNode(node);
        }
    }

    protected void ReorderItemNode(LibraryItemNodeViewModel node)
    {
        if (IsDateGrouped)
        {
            ApplyTreeProjection(expandSelectedParent: false, revealTarget: false);
            return;
        }

        if (node.FolderId is Guid folderId
            && FindFolderNode(folderId) is { } folder
            && LibraryTreeProjection.SortedMove(folder.Items, node, SortOrder) is { } inFolder)
        {
            MoveKeepingSelection(() => folder.Items.Move(inFolder.From, inFolder.To));
            return;
        }

        if (node.FolderId is null
            && LibraryTreeProjection.SortedMove(TreeRoots, node, SortOrder) is { } atRoot)
        {
            MoveKeepingSelection(() => TreeRoots.Move(atRoot.From, atRoot.To));
        }
    }

    /// <summary>Stamps the row with a fresh «Изменён» date and re-sorts it when the order depends on it.</summary>
    protected void MarkItemUpdated(LibraryItemNodeViewModel node)
    {
        node.MarkUpdated(NowProvider());
        ReorderItemNode(node);
    }

    // Avalonia TreeView can clear SelectedItem when the selected node is moved
    // (avaloniaui/avalonia#16279); restore the workspace selection after the move.
    private void MoveKeepingSelection(Action move)
    {
        IsMutatingTree = true;
        try
        {
            move();
        }
        finally
        {
            IsMutatingTree = false;
            RequestTreeSelectionSync(revealBuiltIn: false);
        }
    }

    protected async Task<int> RebuildTreeAsync(
        LibraryTarget? selectTarget = null,
        bool expandSelectedParent = false)
    {
        var version = _navigation.Version;
        if (selectTarget is { } target)
        {
            SetActiveTarget(target);
            version = _navigation.Version;
        }

        if (expandSelectedParent || selectTarget?.Kind == LibraryTargetKind.Folder)
        {
            IsCustomSectionExpanded = true;
        }

        var folders = await ListFoldersAsync();
        var items = await ListItemNodesAsync();
        _tree.SetSnapshot(folders, items);
        OnItemsSnapshotReady(_tree.Items);
        await ApplyTreeProjectionAsync(expandSelectedParent, revealTarget: true);
        if (HasBuiltInCatalog)
        {
            RebuildBuiltInTree(revealSelected: true);
        }

        return version;
    }

    private async Task ApplyTreeProjectionAsync(bool expandSelectedParent, bool revealTarget)
    {
        var expandedParentId = ApplyTreeProjection(expandSelectedParent, revealTarget);
        if (expandedParentId is Guid parentId)
        {
            // Excluded explicitly: CollapsedFolderIdsAfterRebuild unions saved ids back in, and the
            // in-memory set must stay intact until RecordCollapsedFolderIds so a failed write rolls back.
            await PersistCollapsedFoldersAsync(_tree.CollapsedFolderIdsExpanding(parentId));
        }
        else if (!_tree.IsFiltered && !_tree.IsDateGrouped)
        {
            // Filtered/date trees hide folders; only an explicit parent expand is worth saving there.
            await PersistCollapsedFoldersIfChangedAsync();
        }
    }

    private Guid? ApplyTreeProjection(bool expandSelectedParent, bool revealTarget)
    {
        var now = NowProvider();
        var projection = _tree.Project(SortOrder, SearchText, now, MatchesAdditionalFilter);
        var revealItemId = RevealItemId(expandSelectedParent);
        var revealFolderId = ActiveTarget.Kind == LibraryTargetKind.Folder ? ActiveTarget.Id : null;
        // Only created/imported/moved items (expandSelectedParent) and created/renamed folders are reveal
        // targets; re-selecting the already opened item on reload or delete must keep the search.
        if (revealTarget && projection.IsFiltered && _tree.IsHiddenTarget(projection, revealItemId, revealFolderId))
        {
            _suppressSearchProjection = true;
            try
            {
                SearchText = string.Empty;
            }
            finally
            {
                _suppressSearchProjection = false;
            }

            now = NowProvider();
            projection = _tree.Project(SortOrder, SearchText, now, MatchesAdditionalFilter);
        }

        Guid? expandedParentId = null;
        _suppressCollapsedFolderSave = true;
        IsMutatingTree = true;
        try
        {
            var reparented = _tree.ShowProjection(projection, OnFolderNodePropertyChanged, now.Offset);
            OnPropertyChanged(nameof(ShowsDateGroups));
            CustomItemCount = projection.VisibleItemCount;
            NotifySectionVisibilityChanged();

            var target = ResolveCustomSelectionNode();
            if (expandSelectedParent && target is LibraryItemNodeViewModel item)
            {
                expandedParentId = ExpandSelectedParent(item);
            }

            // Drops removed/reparented rows so create cannot target a folder/item that no longer exists.
            var selection = _tree.SelectionAfterProjection(SelectedNode, SelectedNodes, target, reparented);
            SelectedNode = target;
            SetSelectedNodes(selection);
            if (ActiveTarget.Kind != LibraryTargetKind.BuiltInItem)
            {
                SelectedBuiltInNode = null;
            }
        }
        finally
        {
            IsMutatingTree = false;
            _suppressCollapsedFolderSave = false;
            RequestTreeSelectionSync(revealBuiltIn: false);
        }

        return expandedParentId;
    }

    private Guid? RevealItemId(bool expandSelectedParent) =>
        expandSelectedParent && ActiveTarget is { Kind: LibraryTargetKind.CustomItem, Id: Guid id }
            ? id
            : null;

    private Guid? ExpandSelectedParent(LibraryItemNodeViewModel item)
    {
        if (_tree.IsDateGrouped)
        {
            if (_tree.FindParentGroup(item) is LibraryDateGroupNodeViewModel dateGroup && !dateGroup.IsExpanded)
            {
                dateGroup.IsExpanded = true;
                _tree.MarkDateBucketExpanded(dateGroup.Bucket);
            }

            return null;
        }

        if (item.FolderId is Guid parentFolderId && _tree.FindFolder(parentFolderId) is { } folder)
        {
            folder.IsExpanded = true;
            return _tree.CollapsedFolderIds.Contains(parentFolderId) ? parentFolderId : null;
        }

        return null;
    }

    private void OnFolderNodePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Search/date views must not overwrite the saved folder collapsed state.
        if (e.PropertyName != nameof(LibraryFolderNodeViewModel.IsExpanded)
            || _suppressCollapsedFolderSave
            || _tree.IsFiltered
            || _tree.IsDateGrouped)
        {
            return;
        }

        _ = PersistCollapsedFoldersAsync(_tree.CollectCollapsedFolderIds());
    }

    private async Task PersistCollapsedFoldersIfChangedAsync()
    {
        var collapsed = _tree.CollapsedFolderIdsAfterRebuild();
        if (_tree.CollapsedFolderIds.SetEquals(collapsed))
        {
            return;
        }

        await PersistCollapsedFoldersAsync(collapsed);
    }

    private Task PersistCollapsedFoldersAsync(Guid[] collapsed)
    {
        var rollback = _tree.RecordCollapsedFolderIds(collapsed);
        return _preferences.PersistCollapsedFoldersAsync(collapsed, rollback);
    }
}
