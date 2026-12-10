using EduSubmit.Notification;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class NotificationService(NotificationStore notificationStore)
    : EduSubmit.Notification.NotificationService.NotificationServiceBase
{
    public override Task<SendNotificationReply> SendNotification(
        SendNotificationRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Thieu student_id."));
        }

        notificationStore.Publish(new Notification
        {
            NotificationId = request.NotificationId,
            StudentId = request.StudentId,
            Kind = request.Kind,
            Message = request.Message
        });

        return Task.FromResult(new SendNotificationReply
        {
            NotificationId = request.NotificationId,
            Accepted = true
        });
    }

    public override async Task WatchNotifications(
        WatchNotificationsRequest request,
        IServerStreamWriter<Notification> responseStream,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Thieu student_id."));
        }

        var (id, reader) = notificationStore.Subscribe(request.StudentId);
        try
        {
            await foreach (var notification in reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(notification, context.CancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            notificationStore.Unsubscribe(id);
        }
    }
}
