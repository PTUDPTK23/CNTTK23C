using EduSubmit.Grpc;

namespace Grading.GrpcService.Services;

/// <summary>
/// Kho luu tru tam thoi trong bo nho cho lich su cac luot cham bai (BT1).
/// </summary>
public sealed class GradingHistoryStore
{
    private readonly object _lock = new();
    private readonly List<GradeRecord> _records = [];

    /// <summary>
    /// Luu mot ket qua cham bai vao lich su.
    /// </summary>
    public void Add(GradeRecord record)
    {
        lock (_lock)
        {
            _records.Add(record);
        }
    }

    /// <summary>
    /// Lay danh sach lich su cham bai theo ma sinh vien.
    /// </summary>
    public IReadOnlyList<GradeRecord> History(string studentId)
    {
        lock (_lock)
        {
            return _records
                .Where(r => string.Equals(r.StudentId, studentId, StringComparison.OrdinalIgnoreCase))
                .Select(r => r.Clone())
                .ToList();
        }
    }
}
