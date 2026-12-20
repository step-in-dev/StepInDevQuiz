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
            await RebuildTreeAsync(selectItemId: OpenedItemId);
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

    protected Task ReprojectKeepingSelectionAsync()
    {
        if (IsDateGrouped)
        {
            var dateBucket = SelectedNode is LibraryDateGroupNodeViewModel group ? group.Bucket : (LibraryDateBucket?)null;
            // OpenedItemId is the fallback when the selected date bucket disappears after reproject.
            return ApplyTreeProjectionAsync(OpenedItemId, null, false, revealTarget: false, dateBucket);
        }

        var folder = SelectedNode as LibraryFolderNodeViewModel;
        return ApplyTreeProjectionAsync(folder is null ? OpenedItemId : null, folder?.Id, false, revealTarget: false);
    }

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
            var dateBucket = SelectedNode is LibraryDateGroupNodeViewModel group ? group.Bucket : (LibraryDateBucket?)null;
            ApplyTreeProjection(
                OpenedItemId, null, expandSelectedParent: false, revealTarget: false, dateBucket);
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
    // (avaloniaui/avalonia#16279); suppress save-on-deselect and restore the previous selection.
    private void MoveKeepingSelection(Action move)
    {
        var selectedNode = SelectedNode;
        var selectedNodes = SelectedNodes;
        SuppressSelectionHandler = true;
        try
        {
            move();
            SelectedNode = selectedNode;
            SetSelectedNodes(selectedNodes);
        }
        finally
        {
            SuppressSelectionHandler = false;
        }
    }

    protected void RestoreSelectionToOpenedItem()
    {
        if (OpenedItemId is not Guid openId)
        {
            if (SelectedNode is not null)
            {
                ClearCustomSelectionSuppressed();
            }

            return;
        }

        var node = _tree.FindVisibleItem(openId);
        if (node is null || ReferenceEquals(SelectedNode, node))
        {
            return;
        }

        SuppressSelectionHandler = true;
        try
        {
            SelectedNode = node;
            SetSelectedNodes([node]);
        }
        finally
        {
            SuppressSelectionHandler = false;
        }
    }

    protected async Task RebuildTreeAsync(
        Guid? selectItemId = null,
        Guid? selectFolderId = null,
        bool expandSelectedParent = false)
    {
        var folders = await ListFoldersAsync();
        var items = await ListItemNodesAsync();
        _tree.SetSnapshot(folders, items);
        OnItemsSnapshotReady(_tree.Items);
        await ApplyTreeProjectionAsync(selectItemId, selectFolderId, expandSelectedParent, revealTarget: true);
        if (HasBuiltInCatalog)
        {
            RebuildBuiltInTree(revealSelected: true);
        }
    }

    private async Task ApplyTreeProjectionAsync(
        Guid? selectItemId,
        Guid? selectFolderId,
        bool expandSelectedParent,
        bool revealTarget,
        LibraryDateBucket? selectDateBucket = null)
    {
        var expandedParentId = ApplyTreeProjection(
            selectItemId, selectFolderId, expandSelectedParent, revealTarget, selectDateBucket);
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

    private Guid? ApplyTreeProjection(
        Guid? selectItemId,
        Guid? selectFolderId,
        bool expandSelectedParent,
        bool revealTarget,
        LibraryDateBucket? selectDateBucket = null)
    {
        var now = NowProvider();
        var projection = _tree.Project(SortOrder, SearchText, now, MatchesAdditionalFilter);
        // Only created/imported/moved items (expandSelectedParent) and created/renamed folders are reveal
        // targets; re-selecting the already opened item on reload or delete must keep the search.
        var revealItemId = expandSelectedParent ? selectItemId : null;
        if (revealTarget && projection.IsFiltered && _tree.IsHiddenTarget(projection, revealItemId, selectFolderId))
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
        SuppressSelectionHandler = true;
        try
        {
            var reparented = _tree.ShowProjection(projection, OnFolderNodePropertyChanged, now.Offset);
            OnPropertyChanged(nameof(ShowsDateGroups));
            CustomItemCount = projection.VisibleItemCount;
            NotifySectionVisibilityChanged();

            var target = _tree.FindSelectionTarget(selectItemId, selectFolderId, selectDateBucket);
            if (expandSelectedParent && target is LibraryItemNodeViewModel item)
            {
                expandedParentId = ExpandSelectedParent(item);
            }

            // Drops removed/reparented rows so create cannot target a folder/item that no longer exists.
            var selection = _tree.SelectionAfterProjection(SelectedNode, SelectedNodes, target, reparented);
            SelectedNode = target;
            SetSelectedNodes(selection);
        }
        finally
        {
            SuppressSelectionHandler = false;
            _suppressCollapsedFolderSave = false;
        }

        return expandedParentId;
    }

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
