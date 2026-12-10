using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

// Kho nho trong bo nho: luu lich su cham bai va danh sach nguoi dang theo doi (BT1, BT2).
// Trong san xuat thay bang database + message broker.
public sealed class GradeStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, List<GradeRecord>> _history = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<Guid, Channel<GradeRecord>>> _watchers = new(StringComparer.OrdinalIgnoreCase);

    public GradeRecord Add(GradeSubmissionRequest request, int score, string feedback)
    {
        var record = new GradeRecord
        {
            SubmissionId = request.SubmissionId,
            AssignmentId = request.AssignmentId,
            StudentId = request.StudentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        lock (_gate)
        {
            if (!_history.TryGetValue(request.StudentId, out var list))
            {
                list = [];
                _history[request.StudentId] = list;
            }

            list.Add(record);

            // BT2: chi day cho nguoi dang theo doi dung sinh vien nay.
            if (_watchers.TryGetValue(request.StudentId, out var watchers))
            {
                foreach (var channel in watchers.Values)
                {
                    channel.Writer.TryWrite(record);
                }
            }
        }

        return record;
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_gate)
        {
            return _history.TryGetValue(studentId, out var list)
                ? list.ToList()
                : [];
        }
    }

    public (Guid Id, ChannelReader<GradeRecord> Reader) Subscribe(string studentId)
    {
        var channel = Channel.CreateUnbounded<GradeRecord>();
        var id = Guid.NewGuid();

        lock (_gate)
        {
            if (!_watchers.TryGetValue(studentId, out var watchers))
            {
                watchers = [];
                _watchers[studentId] = watchers;
            }

            watchers[id] = channel;
        }

        return (id, channel.Reader);
    }

    public void Unsubscribe(string studentId, Guid id)
    {
        lock (_gate)
        {
            if (_watchers.TryGetValue(studentId, out var watchers))
            {
                if (watchers.Remove(id, out var channel))
                {
                    channel.Writer.TryComplete();
                }

                if (watchers.Count == 0)
                {
                    _watchers.Remove(studentId);
                }
            }
        }
    }
}
