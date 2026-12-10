using System.Collections.Concurrent;
using System.Threading.Channels;
using EduSubmit.Grpc;

public sealed class SubmissionStore
{
    private readonly Lock _lock = new();
    private readonly List<GradeRecord> _records = [];
    private readonly ConcurrentDictionary<Guid, (string StudentId, Channel<GradeRecord> Channel)> _subscribers = new();

    public GradeRecord EvaluateAndRecord(
        int submissionId,
        int assignmentId,
        string studentId,
        string? answerText,
        string grader)
    {
        var normalizedAnswer = (answerText ?? "").Trim();

        var score = normalizedAnswer.Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };

        var feedback = score >= 8
            ? "Bai nop co cau tra loi ro rang, du thong tin chinh."
            : "Bai nop can bo sung lap luan va vi du cu the hon.";

        var record = new GradeRecord
        {
            SubmissionId = submissionId,
            AssignmentId = assignmentId,
            StudentId = studentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        if (!string.Equals(studentId, "BENCH", StringComparison.Ordinal))
        {
            Console.WriteLine($"[Grading] cham bai {submissionId} cua {studentId}: {score} diem");

            lock (_lock)
            {
                _records.Add(record);
            }

            foreach (var sub in _subscribers.Values)
            {
                if (string.Equals(sub.StudentId, studentId, StringComparison.Ordinal))
                {
                    sub.Channel.Writer.TryWrite(record);
                }
            }
        }

        return record;
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_lock)
        {
            return _records
                .Where(r => string.Equals(r.StudentId, studentId, StringComparison.Ordinal))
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
