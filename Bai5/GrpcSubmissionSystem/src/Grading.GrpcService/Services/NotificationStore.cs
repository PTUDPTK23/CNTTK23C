using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

// BT4: kho thong bao trong bo nho, moi sinh vien mot danh sach nguoi theo doi.
public sealed class NotificationStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Dictionary<Guid, Channel<Notification>>> _watchers = new(StringComparer.OrdinalIgnoreCase);

    public (Notification Notification, int Receivers) Publish(
        NotificationKind kind,
        string studentId,
        string message)
    {
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid().ToString("N")[..8],
            Kind = kind,
            StudentId = studentId,
            Message = message,
            SentAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        lock (_gate)
        {
            if (!_watchers.TryGetValue(studentId, out var watchers))
            {
                return (notification, 0);
            }

            foreach (var channel in watchers.Values)
            {
                channel.Writer.TryWrite(notification);
            }

            return (notification, watchers.Count);
        }
    }

    public (Guid Id, ChannelReader<Notification> Reader) Subscribe(string studentId)
    {
        var channel = Channel.CreateUnbounded<Notification>();
        var id = Guid.NewGuid();

        lock (_gate)
        {
            if (!_watchers.TryGetValue(studentId, out var watchers))
            {
                watchers = [];
                _watchers[studentId] = watchers;
            }

            watchers[id] = channel;
        }

        return (id, channel.Reader);
    }

    public void Unsubscribe(string studentId, Guid id)
    {
        lock (_gate)
        {
            if (_watchers.TryGetValue(studentId, out var watchers))
            {
                if (watchers.Remove(id, out var channel))
                {
                    channel.Writer.TryComplete();
                }

                if (watchers.Count == 0)
                {
                    _watchers.Remove(studentId);
                }
            }
        }
    }
}
