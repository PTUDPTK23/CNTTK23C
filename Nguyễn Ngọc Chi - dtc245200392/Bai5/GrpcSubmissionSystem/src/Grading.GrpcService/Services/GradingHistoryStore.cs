using System.Collections.Concurrent;
using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

public sealed class GradingHistoryStore
{
    private readonly ConcurrentDictionary<string, List<GradeRecord>> _recordsByStudent =
        new(StringComparer.OrdinalIgnoreCase);

    public void Add(GradeRecord record)
    {
        var list = _recordsByStudent.GetOrAdd(record.StudentId, _ => new List<GradeRecord>());
        lock (list)
        {
            list.Add(record);
        }
    }

    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        if (!_recordsByStudent.TryGetValue(studentId, out var list))
            return Array.Empty<GradeRecord>();

        lock (list)
        {
            return list.ToArray();
        }
    }
}
