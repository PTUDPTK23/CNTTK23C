using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

/// <summary>
/// Kho lưu lịch sử chấm bài trong bộ nhớ (Singleton, đồng bộ an toàn đa luồng) phục vụ BT1.
/// </summary>
public sealed class SubmissionHistoryStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, List<GradeRecord>> _recordsByStudent = new(StringComparer.Ordinal);

    public void Add(GradeRecord record)
    {
        if (string.IsNullOrWhiteSpace(record.StudentId))
        {
            return;
        }

        var studentId = record.StudentId.Trim();
        lock (_lock)
        {
            if (!_recordsByStudent.TryGetValue(studentId, out var list))
            {
                list = [];
                _recordsByStudent[studentId] = list;
            }

            list.Add(record);
        }
    }

    public IReadOnlyList<GradeRecord> GetHistory(string studentId)
    {
        var key = studentId.Trim();
        lock (_lock)
        {
            if (!_recordsByStudent.TryGetValue(key, out var list))
            {
                return [];
            }

            // Trả về bản sao giữ nguyên thứ tự thời gian đã chấm
            return list.Select(r => r.Clone()).ToList();
        }
    }
}
