using System.Collections.Concurrent;
using EventDrivenNotificationSystem.Contracts;

namespace Notification.Api.Services;

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _notifications = new();

    public void Save(SubmissionNotification notification) =>
        _notifications[notification.SubmissionId] = notification;

    public bool TryGet(int submissionId, out SubmissionNotification? notification) =>
        _notifications.TryGetValue(submissionId, out notification);
}
