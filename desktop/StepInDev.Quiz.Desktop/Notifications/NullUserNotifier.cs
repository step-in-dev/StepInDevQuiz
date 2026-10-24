using Avalonia.Controls.Notifications;

namespace StepInDev.Quiz.Desktop.Notifications;

public sealed class NullUserNotifier : IUserNotifier
{
    public static NullUserNotifier Instance { get; } = new();

    private NullUserNotifier()
    {
    }

    public void Show(string message, NotificationType type)
    {
    }
}
