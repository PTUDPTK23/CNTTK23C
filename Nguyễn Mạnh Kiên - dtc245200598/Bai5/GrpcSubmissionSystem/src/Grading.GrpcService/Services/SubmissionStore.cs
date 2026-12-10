using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class SubmissionStore
{
    private readonly List<GradeRecord> _records = new();
    private readonly object _lock = new();
    private int _nextId = 1000;

    public int NextId() => Interlocked.Increment(ref _nextId);

    public void Add(GradeRecord record)
    {
        lock (_lock)
        {
            _records.Add(record);
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_lock)
        {
            return _records
                .Where(r => r.StudentId.Equals(studentId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
    }
}
