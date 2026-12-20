namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryWorkspaceViewModel
{
    public Task SelectNodeAsync(ViewModelBase? node) =>
        NavigateToAsync(
            LibraryTarget.FromCustomNode(node),
            node is null ? [] : [node]);

    public Task HandleCustomTreeSelectionChangedAsync(
        IReadOnlyList<ViewModelBase> selectedNodes,
        ViewModelBase? primaryNode) =>
        NavigateToAsync(LibraryTarget.FromCustomNode(primaryNode), selectedNodes);

    protected bool IsNavigationCurrent(int version) => _navigation.IsCurrent(version);

    protected virtual Task OpenWorkspacePanelAsync(string key, int navigationVersion) => Task.CompletedTask;

    protected virtual void OnActiveTargetChanged()
    {
    }

    protected async Task NavigateToAsync(
        LibraryTarget target,
        IReadOnlyList<ViewModelBase>? customMultiSelection = null)
    {
        if (_navigation.IsAlreadySatisfied(target, OpenedTarget))
        {
            if (customMultiSelection is not null)
            {
                SetSelectedNodes(customMultiSelection);
                RequestTreeSelectionSync(revealBuiltIn: false);
            }

            return;
        }

        var version = _navigation.BeginNavigation(target);
        OnActiveTargetChanged();
        ApplySelectionFromTarget(
            customMultiSelection,
            revealBuiltIn: target.Kind == LibraryTargetKind.BuiltInItem);

        if (target.SwitchesRightPane && OpenedTarget == target)
        {
            _navigation.CompleteNavigation(version);
            return;
        }

        try
        {
            await EnsureCurrentSavedAsync();
            if (!_navigation.IsCurrent(version))
            {
                return;
            }

            await OpenTargetCoreAsync(target, version);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
            if (target.SwitchesRightPane && _navigation.IsCurrent(version))
            {
                RestoreSelectionToOpened();
            }
        }
        finally
        {
            _navigation.CompleteNavigation(version);
        }
    }

    protected void RequestTreeSelectionSync(bool revealBuiltIn) =>
        TreeSelectionSyncRequested?.Invoke(revealBuiltIn);

    private async Task OpenTargetCoreAsync(LibraryTarget target, int version)
    {
        switch (target.Kind)
        {
            case LibraryTargetKind.CustomItem when target.Id is Guid itemId:
                await OpenItemAsync(itemId, version);
                break;
            case LibraryTargetKind.BuiltInItem when target.Key is { } builtInId:
                if (FindBuiltInNode(builtInId) is { } item)
                {
                    await OpenBuiltInItemAsync(item);
                }

                break;
            case LibraryTargetKind.WorkspacePanel when target.Key is { } key:
                await OpenWorkspacePanelAsync(key, version);
                break;
        }
    }

    private void ApplySelectionFromTarget(
        IReadOnlyList<ViewModelBase>? customMultiSelection,
        bool revealBuiltIn)
    {
        IsMutatingTree = true;
        try
        {
            ApplyHighlightFromActiveTarget(customMultiSelection, revealBuiltIn);
        }
        finally
        {
            IsMutatingTree = false;
            RequestTreeSelectionSync(revealBuiltIn);
        }
    }

    private void ApplyHighlightFromActiveTarget(
        IReadOnlyList<ViewModelBase>? customMultiSelection,
        bool revealBuiltIn)
    {
        var target = _navigation.ActiveTarget;
        if (target.Kind == LibraryTargetKind.BuiltInItem && target.Key is { } builtInId)
        {
            SelectedNode = null;
            SetSelectedNodes([]);
            SelectedBuiltInNode = FindBuiltInNode(builtInId);
            if (revealBuiltIn && SelectedBuiltInNode is { } builtIn)
            {
                RevealBuiltInNode(builtIn);
            }

            return;
        }

        SelectedBuiltInNode = null;
        var node = ResolveCustomSelectionNode();
        SelectedNode = node;
        if (customMultiSelection is not null)
        {
            SetSelectedNodes(customMultiSelection);
            return;
        }

        SetSelectedNodes(node is null ? [] : [node]);
    }

    private ViewModelBase? ResolveCustomSelectionNode()
    {
        var target = _navigation.ActiveTarget;
        var node = _tree.FindSelectionTarget(target, OpenedTarget);
        if (node is not null
            || target.Kind != LibraryTargetKind.DateGroup
            || OpenedTarget.Kind != LibraryTargetKind.CustomItem)
        {
            return node;
        }

        _navigation.SetTarget(OpenedTarget);
        OnActiveTargetChanged();
        return _tree.FindSelectionTarget(OpenedTarget);
    }

    private void RestoreSelectionToOpened()
    {
        _navigation.SetTarget(OpenedTarget);
        OnActiveTargetChanged();
        ApplySelectionFromTarget(
            customMultiSelection: null,
            revealBuiltIn: OpenedTarget.Kind == LibraryTargetKind.BuiltInItem);
    }

    private void SetActiveTarget(LibraryTarget target)
    {
        _navigation.SetTarget(target);
        OnActiveTargetChanged();
    }
}
