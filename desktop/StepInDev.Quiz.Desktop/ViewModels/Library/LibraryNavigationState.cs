namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Active sidebar target plus a monotonic version so in-flight saves and loads can detect supersession.
/// </summary>
public sealed class LibraryNavigationState
{
    private int _version;

    public LibraryTarget ActiveTarget { get; private set; } = LibraryTarget.None;

    public LibraryTarget? InFlightTarget { get; private set; }

    public int Version => _version;

    public bool IsCurrent(int version) => _version == version;

    public bool IsAlreadySatisfied(LibraryTarget target, LibraryTarget openedTarget)
    {
        if (ActiveTarget != target)
        {
            return false;
        }

        if (InFlightTarget == target)
        {
            return true;
        }

        return !target.SwitchesRightPane || openedTarget == target;
    }

    public int BeginNavigation(LibraryTarget target)
    {
        ActiveTarget = target;
        InFlightTarget = target;
        return ++_version;
    }

    public void CompleteNavigation(int version)
    {
        if (_version == version)
        {
            InFlightTarget = null;
        }
    }

    /// <summary>Sets the active target programmatically (load, create, delete, rollback) and cancels stale loads.</summary>
    public int SetTarget(LibraryTarget target)
    {
        ActiveTarget = target;
        InFlightTarget = null;
        return ++_version;
    }
}
