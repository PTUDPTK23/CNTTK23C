using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class GradingHistoryStore
{
    private readonly List<GradeRecord> _records = [];
    private readonly ConcurrentDictionary<Guid, Channel<GradeRecord>> _subscribers = new();
    private readonly object _sync = new();

    public void Add(GradeRecord record)
    {
        lock (_sync)
            _records.Add(record);

        foreach (var channel in _subscribers.Values)
            channel.Writer.TryWrite(record);
    }

    public IReadOnlyList<GradeRecord> GetForStudent(string studentId)
    {
        lock (_sync)
            return _records.Where(r => r.StudentId == studentId).Select(r => r.Clone()).ToList();
    }

    public async IAsyncEnumerable<GradeRecord> Watch(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<GradeRecord>();
        _subscribers[id] = channel;
        try
        {
            await foreach (var record in channel.Reader.ReadAllAsync(cancellationToken))
                yield return record;
        }
        finally
        {
            _subscribers.TryRemove(id, out _);
            channel.Writer.TryComplete();
        }
    }
}
