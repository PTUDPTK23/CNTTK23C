using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

/// <summary>
/// Kho nho ghi lai moi lan cham (BT1) va day bai moi vao tung luong dang theo doi (BT2).
/// </summary>
public sealed class GradingStore
{
    private readonly object _lock = new();
    private readonly List<GradeRecord> _records = new();
    private readonly Dictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public void Add(GradeRecord record)
    {
        lock (_lock)
        {
            _records.Add(record);
            foreach (var sub in _subscribers.Values)
            {
                if (sub.StudentId == record.StudentId)
                    sub.Channel.Writer.TryWrite(record);
            }
        }
    }

    public List<GradeRecord> History(string studentId)
    {
        lock (_lock)
        {
            return _records.Where(r => r.StudentId == studentId).ToList();
        }
    }

    public (Guid Id, ChannelReader<GradeRecord> Reader) Subscribe(string studentId)
    {
        var channel = Channel.CreateUnbounded<GradeRecord>();
        var id = Guid.NewGuid();
        lock (_lock)
        {
            _subscribers[id] = (studentId, channel);
        }
        return (id, channel.Reader);
    }

    public void Unsubscribe(Guid id)
    {
        lock (_lock)
        {
            if (_subscribers.Remove(id, out var sub))
                sub.Channel.Writer.TryComplete();
        }
    }
}
