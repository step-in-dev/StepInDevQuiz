using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace StepInDev.Quiz.Desktop.Notifications;

public sealed class WindowUserNotifier : IUserNotifier
{
    private static readonly TimeSpan SuccessExpiration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan WarningExpiration = TimeSpan.FromSeconds(8);

    private readonly TopLevel _topLevel;
    private readonly HashSet<(string Message, NotificationType Type)> _active = [];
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

        Dispatcher.UIThread.Post(() => ShowCore(message, type));
    }

    private void ShowCore(string message, NotificationType type)
    {
        var key = (message, type);
        if (!_active.Add(key))
        {
            return;
        }

        var manager = EnsureManager();
        var expiration = ResolveExpiration(type);
        void ShowNotification() =>
            manager.Show(message, type, expiration, onClick: null, onClose: () => _active.Remove(key));

        // WindowNotificationManager keeps a temporary list until its template is applied.
        // The first Show before that lands in the temp list and is discarded when
        // PART_Items.Children takes over — apply the template first, or wait for it.
        manager.ApplyTemplate();
        if (manager.GetVisualChildren().Any())
        {
            ShowNotification();
            return;
        }

        void OnTemplateApplied(object? sender, TemplateAppliedEventArgs e)
        {
            manager.TemplateApplied -= OnTemplateApplied;
            ShowNotification();
        }

        manager.TemplateApplied += OnTemplateApplied;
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
        _manager.DetachedFromVisualTree += OnManagerDetached;
        return _manager;
    }

    private void OnManagerDetached(object? sender, VisualTreeAttachmentEventArgs e) => _active.Clear();

    private static TimeSpan ResolveExpiration(NotificationType type) => type switch
    {
        // Zero keeps the card open until the user clicks it (Avalonia default).
        NotificationType.Error => TimeSpan.Zero,
        NotificationType.Warning => WarningExpiration,
        _ => SuccessExpiration
    };
}
