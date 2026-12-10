using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

/// <summary>Kho nho ghi lai moi lan cham (BT1) va day bai moi vao tung luong dang theo doi (BT2).</summary>
public sealed class GradeStore
{
    private readonly object _lock = new();
    private readonly List<GradeRecord> _records = new();
    private readonly Dictionary<int, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();
    private int _nextSubscriberId;

    public void Add(GradeRecord record)
    {
        lock (_lock)
        {
            _records.Add(record);
            foreach (var (_, sub) in _subscribers)
            {
                if (sub.StudentId == record.StudentId)
                    sub.Channel.Writer.TryWrite(record);
            }
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_lock)
            return _records.Where(r => r.StudentId == studentId).ToList();
    }

    public (int Id, ChannelReader<GradeRecord> Reader) Subscribe(string studentId)
    {
        var channel = Channel.CreateUnbounded<GradeRecord>();
        lock (_lock)
        {
            var id = ++_nextSubscriberId;
            _subscribers[id] = (studentId, channel);
            return (id, channel.Reader);
        }
    }

    public void Unsubscribe(int id)
    {
        lock (_lock)
        {
            if (_subscribers.Remove(id, out var sub))
                sub.Channel.Writer.TryComplete();
        }
    }
}
