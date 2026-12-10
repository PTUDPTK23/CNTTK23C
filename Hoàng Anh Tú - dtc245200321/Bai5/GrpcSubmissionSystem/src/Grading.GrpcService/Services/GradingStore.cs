using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class GradingStore
{
    private readonly object _gate = new();
    private readonly List<GradeRecord> _records = [];
    private readonly Dictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = [];

    public void Add(GradeRecord record)
    {
        lock (_gate)
        {
            _records.Add(record);
            foreach (var subscriber in _subscribers.Values)
            {
                if (string.Equals(subscriber.StudentId, record.StudentId, StringComparison.OrdinalIgnoreCase))
                    subscriber.Channel.Writer.TryWrite(record);
            }
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_gate)
        {
            return _records
                .Where(record => string.Equals(record.StudentId, studentId, StringComparison.OrdinalIgnoreCase))
                .Select(record => record.Clone())
                .ToArray();
        }
    }

    public (Guid Id, ChannelReader<GradeRecord> Reader) Subscribe(string studentId)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<GradeRecord>(new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        lock (_gate)
            _subscribers.Add(id, (studentId, channel));

        return (id, channel.Reader);
    }

    public void Unsubscribe(Guid id)
    {
        lock (_gate)
        {
            if (_subscribers.Remove(id, out var subscriber))
                subscriber.Channel.Writer.TryComplete();
        }
    }
}
