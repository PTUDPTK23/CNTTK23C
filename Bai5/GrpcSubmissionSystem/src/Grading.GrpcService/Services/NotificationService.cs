using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

// BT4: hien thuc 2 rpc cua notification.proto de chung minh hop dong chay duoc.
public sealed class NotificationService : EduSubmit.Grpc.NotificationService.NotificationServiceBase
{
    private readonly NotificationStore _store;

    public NotificationService(NotificationStore store)
    {
        _store = store;
    }

    public override Task<SendNotificationReply> SendNotification(
        SendNotificationRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));
        }

        if (request.Kind == NotificationKind.Unspecified)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu loai thong bao (kind)."));
        }

        var (notification, receivers) = _store.Publish(request.Kind, request.StudentId, request.Message);
        Console.WriteLine($"[Notification] {notification.Kind} -> {request.StudentId}: {request.Message}");

        return Task.FromResult(new SendNotificationReply
        {
            NotificationId = notification.NotificationId,
            SentAt = notification.SentAt,
            Receivers = receivers
        });
    }

    public override async Task WatchNotifications(
        WatchNotificationsRequest request,
        IServerStreamWriter<Notification> responseStream,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));
        }

        var (id, reader) = _store.Subscribe(request.StudentId);

        try
        {
            await foreach (var notification in reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(notification);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _store.Unsubscribe(request.StudentId, id);
        }
    }
}
