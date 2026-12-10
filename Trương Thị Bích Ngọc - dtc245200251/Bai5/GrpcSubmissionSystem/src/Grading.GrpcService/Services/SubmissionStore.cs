using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<string, List<GradeRecord>> _history = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public void Add(GradeRecord record)
    {
        var list = _history.GetOrAdd(record.StudentId, _ => new List<GradeRecord>());
        lock (list)
        {
            list.Add(record);
        }

        foreach (var entry in _subscribers.Values)
        {
            if (string.Equals(entry.StudentId, record.StudentId, StringComparison.OrdinalIgnoreCase))
            {
                entry.Channel.Writer.TryWrite(record);
            }
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        if (!_history.TryGetValue(studentId, out var list))
            return Array.Empty<GradeRecord>();

        lock (list)
        {
            return list.ToArray();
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
        if (_subscribers.TryRemove(id, out var entry))
        {
            entry.Channel.Writer.TryComplete();
        }
    }
}
