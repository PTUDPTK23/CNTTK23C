using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

/// <summary>
/// Kho luu tru lich su cham bai trong bo nho (BT1) va kenh phat su kien thoi gian thực theo sinh vien (BT2).
/// </summary>
public sealed class SubmissionStore
{
    private readonly object _historyLock = new();
    private readonly List<GradeRecord> _records = [];
    private readonly ConcurrentDictionary<Guid, Subscription> _subscribers = new();

    private sealed record Subscription(string StudentId, Channel<GradeRecord> Channel);

    public void Record(GradeRecord record)
    {
        lock (_historyLock)
        {
            _records.Add(record.Clone());
        }

        foreach (var (_, sub) in _subscribers)
        {
            if (string.Equals(sub.StudentId, record.StudentId, StringComparison.Ordinal))
            {
                sub.Channel.Writer.TryWrite(record.Clone());
            }
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_historyLock)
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
        var channel = Channel.CreateUnbounded<GradeRecord>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        _subscribers[id] = new Subscription(studentId, channel);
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
