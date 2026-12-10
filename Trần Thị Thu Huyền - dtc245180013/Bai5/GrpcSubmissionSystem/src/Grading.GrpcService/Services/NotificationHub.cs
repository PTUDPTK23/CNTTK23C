using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using EduSubmit.Notifications;

namespace Grading.GrpcService.Services;

public sealed class NotificationHub
{
    private readonly ConcurrentDictionary<Guid, Channel<Notification>> _subscribers = new();

    public void Publish(Notification notification)
    {
        foreach (var channel in _subscribers.Values)
            channel.Writer.TryWrite(notification);
    }

    public async IAsyncEnumerable<Notification> Watch(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<Notification>();
        _subscribers[id] = channel;
        try
        {
            await foreach (var notification in channel.Reader.ReadAllAsync(cancellationToken))
                yield return notification;
        }
        finally
        {
            _subscribers.TryRemove(id, out _);
            channel.Writer.TryComplete();
        }
    }
}
