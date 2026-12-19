using System.Collections.Concurrent;

namespace Submission.Api;

/// <summary>Trạng thái một bài nộp trong kho in-memory. Hệ thống thật thay bằng CSDL.</summary>
public sealed record SubmissionState(int SubmissionId, string Status, int? Score, string? GradedBy);

/// <summary>
/// Kho trạng thái bài nộp. ConcurrentDictionary + Interlocked an toàn khi nhiều request cùng lúc.
/// </summary>
public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, SubmissionState> _submissions = new();
    private int _lastId = 1000;

    /// <summary>Cấp mã bài nộp mới (1001, 1002...) và ghi trạng thái ban đầu Processing.</summary>
    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _lastId);
        _submissions[id] = new SubmissionState(id, "Processing", null, null);
        return id;
    }

    public SubmissionState? Get(int submissionId) =>
        _submissions.TryGetValue(submissionId, out var state) ? state : null;

    public string? GetStatus(int submissionId) => Get(submissionId)?.Status;

    /// <summary>Lời giải mở rộng: worker báo điểm xong, bài chuyển Processing -> Graded.</summary>
    public bool MarkGraded(int submissionId, int score, string gradedBy)
    {
        while (true)
        {
            if (!_submissions.TryGetValue(submissionId, out var current))
            {
                return false;
            }

            var updated = current with { Status = "Graded", Score = score, GradedBy = gradedBy };
            if (_submissions.TryUpdate(submissionId, updated, current))
            {
                return true;
            }
        }
    }
}
