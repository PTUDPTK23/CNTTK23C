using System.Collections.Concurrent;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class GradeHistoryStore
{
    private readonly ConcurrentQueue<GradeRecord> _records = new();

    public void Add(GradeRecord record) => _records.Enqueue(record);

    public IReadOnlyList<GradeRecord> History(string studentId)
        => _records
            .Where(r => string.Equals(r.StudentId, studentId, StringComparison.OrdinalIgnoreCase))
            .ToList();
}
