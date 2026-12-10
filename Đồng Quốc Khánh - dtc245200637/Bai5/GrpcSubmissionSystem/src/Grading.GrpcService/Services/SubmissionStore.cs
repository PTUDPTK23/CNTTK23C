using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class SubmissionStore
{
    private readonly List<GradeRecord> _records = [];
    private readonly Lock _lock = new();
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public void Add(GradeRecord record)
    {
        lock (_lock)
        {
            _records.Add(record);
        }

        foreach (var (_, sub) in _subscribers)
        {
            if (string.Equals(sub.StudentId, record.StudentId, StringComparison.Ordinal))
            {
                sub.Channel.Writer.TryWrite(record);
            }
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_lock)
        {
            return _records
                .Where(r => string.Equals(r.StudentId, studentId, StringComparison.Ordinal))
                .Select(r => r.Clone())
                .ToList();
        }
    }

    public (Guid Id, ChannelReader<GradeRecord> Reader) Subscribe(string studentId)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<GradeRecord>();
        _subscribers[id] = (studentId, channel);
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
