using EduSubmit.Notifications;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class NotificationGrpcService(NotificationHub hub)
    : NotificationService.NotificationServiceBase
{
    public override Task<SendNotificationReply> SendNotification(
        SendNotificationRequest request, ServerCallContext context)
    {
        hub.Publish(new Notification
        {
            StudentId = request.StudentId,
            Message = request.Message,
            SentAt = DateTimeOffset.UtcNow.ToString("O")
        });
        return Task.FromResult(new SendNotificationReply { Accepted = true });
    }

    public override async Task WatchNotifications(
        WatchNotificationsRequest request,
        IServerStreamWriter<Notification> responseStream,
        ServerCallContext context)
    {
        await foreach (var notification in hub.Watch(context.CancellationToken))
        {
            if (notification.StudentId == request.StudentId)
                await responseStream.WriteAsync(notification);
        }
    }
}
