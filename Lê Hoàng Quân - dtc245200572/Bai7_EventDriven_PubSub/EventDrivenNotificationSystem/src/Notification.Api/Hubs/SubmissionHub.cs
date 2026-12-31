using Microsoft.AspNetCore.SignalR;

namespace Notification.Api.Hubs;

public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int submissionId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, SubmissionGroups.ForSubmission(submissionId));
}
