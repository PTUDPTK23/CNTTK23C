using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

/// <summary>
/// Stores graded submission records in memory and broadcasts new results to active WatchSubmissions streams.
/// </summary>
public sealed class GradingStore
{
    private readonly ConcurrentDictionary<string, List<GradeRecord>> _historyByStudent = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();
    private readonly object _historyLock = new();

    public void Record(GradeRecord record)
    {
        var list = _historyByStudent.GetOrAdd(record.StudentId, _ => new List<GradeRecord>());
        lock (_historyLock)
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
        if (!_historyByStudent.TryGetValue(studentId, out var list))
            return Array.Empty<GradeRecord>();

        lock (_historyLock)
        {
            return list.ToArray();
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
