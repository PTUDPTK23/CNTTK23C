using System.Collections.Concurrent;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace Notification.Api;

public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int submissionId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, SubmissionGroups.ForSubmission(submissionId));
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();

    public void Save(SubmissionNotification notification) => _items[notification.SubmissionId] = notification;

    public SubmissionNotification? Get(int submissionId) =>
        _items.TryGetValue(submissionId, out var notification) ? notification : null;
}
