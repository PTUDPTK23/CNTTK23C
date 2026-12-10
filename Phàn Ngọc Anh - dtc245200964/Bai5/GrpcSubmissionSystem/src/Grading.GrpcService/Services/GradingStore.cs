using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class GradingStore
{
    private readonly ConcurrentBag<GradeRecord> _records = new();
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public void AddAndPublish(GradeRecord record)
    {
        _records.Add(record);

        foreach (var (_, sub) in _subscribers)
        {
            if (sub.StudentId.Equals(record.StudentId, StringComparison.OrdinalIgnoreCase))
            {
                sub.Channel.Writer.TryWrite(record);
            }
        }
    }

    public IEnumerable<GradeRecord> History(string studentId)
        => _records
            .Where(r => r.StudentId.Equals(studentId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.SubmissionId);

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
