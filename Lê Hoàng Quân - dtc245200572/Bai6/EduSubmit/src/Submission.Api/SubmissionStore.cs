using System.Collections.Concurrent;
using EduSubmit.Contracts;

namespace Submission.Api;

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, SubmissionStatusResponse> _statuses = new();
    private int _nextSubmissionId;

    public int Create()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId);
        _statuses[submissionId] = new SubmissionStatusResponse(submissionId, "Processing");
        return submissionId;
    }

    public SubmissionStatusResponse? Get(int submissionId)
        => _statuses.TryGetValue(submissionId, out var status) ? status : null;

    public void SetGraded(int submissionId, int score)
    {
        _statuses.AddOrUpdate(
            submissionId,
            _ => new SubmissionStatusResponse(submissionId, "Graded", score),
            (_, _) => new SubmissionStatusResponse(submissionId, "Graded", score));
    }

    public bool Remove(int submissionId) => _statuses.TryRemove(submissionId, out _);
}
