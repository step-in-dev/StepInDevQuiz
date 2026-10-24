using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Threading;

namespace StepInDev.Quiz.Desktop.Notifications;

public sealed class WindowUserNotifier : IUserNotifier
{
    private static readonly TimeSpan SuccessExpiration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ErrorExpiration = TimeSpan.FromSeconds(8);

    private readonly TopLevel _topLevel;
    private WindowNotificationManager? _manager;

    public WindowUserNotifier(TopLevel topLevel)
    {
        ArgumentNullException.ThrowIfNull(topLevel);
        _topLevel = topLevel;
    }

    public void Show(string message, NotificationType type)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
            EnsureManager().Show(message, type, ResolveExpiration(type)));
    }

    private WindowNotificationManager EnsureManager()
    {
        if (_manager is not null)
        {
            return _manager;
        }

        _manager = new WindowNotificationManager(_topLevel)
        {
            Position = NotificationPosition.BottomRight,
            MaxItems = 3
        };
        return _manager;
    }

    private static TimeSpan ResolveExpiration(NotificationType type) =>
        type is NotificationType.Warning or NotificationType.Error
            ? ErrorExpiration
            : SuccessExpiration;
}
