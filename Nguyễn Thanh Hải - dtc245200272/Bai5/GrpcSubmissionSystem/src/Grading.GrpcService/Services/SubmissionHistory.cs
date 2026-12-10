using System.Collections.Concurrent;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class SubmissionHistory
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<GradeRecord>> _records = new();

    public void Add(GradeRecord record) =>
        _records.GetOrAdd(record.StudentId, _ => new ConcurrentQueue<GradeRecord>()).Enqueue(record);

    public IReadOnlyCollection<GradeRecord> ForStudent(string studentId) =>
        _records.TryGetValue(studentId, out var records)
            ? records.ToArray()
            : Array.Empty<GradeRecord>();
}
