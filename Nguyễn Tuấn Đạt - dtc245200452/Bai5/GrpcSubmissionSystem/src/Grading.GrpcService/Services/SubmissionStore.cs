using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class SubmissionStore
{
    private readonly object _historyLock = new();
    private readonly List<GradeRecord> _records = [];
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public void Record(GradeRecord record)
    {
        lock (_historyLock)
        {
            _records.Add(record);
        }

        foreach (var (_, (studentFilter, channel)) in _subscribers)
        {
            if (string.IsNullOrWhiteSpace(studentFilter) ||
                string.Equals(studentFilter, record.StudentId, StringComparison.OrdinalIgnoreCase))
            {
                channel.Writer.TryWrite(record.Clone());
            }
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_historyLock)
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
        if (_subscribers.TryRemove(id, out var entry))
        {
            entry.Channel.Writer.TryComplete();
        }
    }
}
