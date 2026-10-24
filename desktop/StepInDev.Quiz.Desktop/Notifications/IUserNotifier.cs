using Avalonia.Controls.Notifications;

namespace StepInDev.Quiz.Desktop.Notifications;

public interface IUserNotifier
{
    void Show(string message, NotificationType type);
}
