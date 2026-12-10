using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

/// <summary>
/// Thread-safe in-memory store for grading history (BT1) and live streaming subscriptions (BT2).
/// </summary>
public sealed class GradingStore
{
    private readonly List<GradeRecord> _records = [];
    private readonly Lock _lock = new();
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public void Add(GradeRecord record)
    {
        lock (_lock)
        {
            _records.Add(record.Clone());
        }

        foreach (var (_, sub) in _subscribers)
        {
            if (string.IsNullOrEmpty(sub.StudentId) ||
                string.Equals(sub.StudentId, record.StudentId, StringComparison.OrdinalIgnoreCase))
            {
                sub.Channel.Writer.TryWrite(record.Clone());
            }
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_lock)
        {
            return _records
                .Where(r => string.Equals(r.StudentId, studentId, StringComparison.OrdinalIgnoreCase))
                .Select(r => r.Clone())
                .ToList();
        }
    }

    public (Guid Id, ChannelReader<GradeRecord> Reader) Subscribe(string studentId)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<GradeRecord>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
        _subscribers[id] = (studentId.Trim(), channel);
        return (id, channel.Reader);
    }

    public void Unsubscribe(Guid id)
    {
        if (_subscribers.TryRemove(id, out var sub))
        {
            sub.Channel.Writer.TryComplete();
        }
    }
}
