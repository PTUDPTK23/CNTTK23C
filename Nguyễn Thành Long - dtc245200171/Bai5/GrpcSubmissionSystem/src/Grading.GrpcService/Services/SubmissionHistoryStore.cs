using System.Threading.Channels;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class SubmissionHistoryStore
{
    private readonly object _lock = new();
    private readonly List<SubmissionRecord> _records = new();
    private readonly Dictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public SubmissionRecord Add(
        int submissionId,
        int assignmentId,
        string studentId,
        int score,
        string feedback)
    {
        var record = new SubmissionRecord(
            submissionId,
            assignmentId,
            studentId,
            score,
            feedback,
            DateTime.UtcNow.ToString("O"));

        lock (_lock)
        {
            _records.Add(record);
            foreach (var (id, subscriber) in _subscribers
                         .Where(pair => pair.Value.StudentId == studentId)
                         .ToArray())
            {
                subscriber.Channel.Writer.TryWrite(new GradeRecord
                {
                    SubmissionId = record.SubmissionId,
                    AssignmentId = record.AssignmentId,
                    StudentId = record.StudentId,
                    Score = record.Score,
                    Feedback = record.Feedback,
                    GradedAt = record.GradedAt
                });
            }
        }

        return record;
    }

    public (Guid Id, ChannelReader<GradeRecord> Reader) Subscribe(string studentId)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateUnbounded<GradeRecord>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        lock (_lock)
        {
            _subscribers[id] = (studentId, channel);
        }

        return (id, channel.Reader);
    }

    public void Unsubscribe(Guid id)
    {
        lock (_lock)
        {
            if (_subscribers.Remove(id, out var subscriber))
            {
                subscriber.Channel.Writer.TryComplete();
            }
        }
    }

    public IReadOnlyList<SubmissionRecord> GetByStudent(string studentId)
    {
        lock (_lock)
        {
            return _records
                .Where(record => record.StudentId == studentId)
                .ToArray();
        }
    }
}

public sealed record SubmissionRecord(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Feedback,
    string GradedAt);
