using System.Threading.Channels;
using EduSubmit.Notification;

namespace Grading.GrpcService.Services;

public sealed class NotificationStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, (string StudentId, Channel<Notification> Channel)> _subscribers = new();

    public void Publish(Notification notification)
    {
        lock (_gate)
        {
            foreach (var subscriber in _subscribers.Values
                         .Where(item => item.StudentId == notification.StudentId))
            {
                subscriber.Channel.Writer.TryWrite(notification);
            }
        }
    }

    public (Guid Id, ChannelReader<Notification> Reader) Subscribe(string studentId)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<Notification>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        lock (_gate)
        {
            _subscribers[id] = (studentId, channel);
        }

        return (id, channel.Reader);
    }

    public void Unsubscribe(Guid id)
    {
        lock (_gate)
        {
            if (_subscribers.Remove(id, out var subscriber))
            {
                subscriber.Channel.Writer.TryComplete();
            }
        }
    }
}
