using Avalonia.Controls.Notifications;
using StepInDev.Quiz.Desktop.Notifications;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class RecordingUserNotifier : IUserNotifier
{
    private readonly List<(string Message, NotificationType Type)> _notifications = [];

    public IReadOnlyList<(string Message, NotificationType Type)> Notifications => _notifications;

    public IEnumerable<string> Errors =>
        _notifications
            .Where(notification => notification.Type == NotificationType.Error)
            .Select(notification => notification.Message);

    public IEnumerable<string> Successes =>
        _notifications
            .Where(notification => notification.Type == NotificationType.Success)
            .Select(notification => notification.Message);

    public void Show(string message, NotificationType type) =>
        _notifications.Add((message, type));

    public void Clear() => _notifications.Clear();
}
