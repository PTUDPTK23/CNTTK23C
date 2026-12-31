using System.Collections.Concurrent;
using EduSubmit.Contracts;

namespace Submission.Api;

public sealed class SubmissionStore
{
    private int _nextId = 1000;
    private readonly ConcurrentDictionary<int, SubmissionStatusResponse> _items = new();

    public SubmissionStatusResponse CreatePending(SubmitAssignmentRequest request, DateTimeOffset submittedAt)
    {
        var id = Interlocked.Increment(ref _nextId);
        var item = new SubmissionStatusResponse(
            SubmissionId: id,
            StudentId: request.StudentId.Trim(),
            AssignmentCode: string.IsNullOrWhiteSpace(request.AssignmentCode) ? "ASSIGN-01" : request.AssignmentCode.Trim(),
            Status: "Processing",
            SubmittedAt: submittedAt);

        _items[id] = item;
        return item;
    }

    public bool TryGet(int submissionId, out SubmissionStatusResponse? status)
        => _items.TryGetValue(submissionId, out status);

    public void Remove(int submissionId)
        => _items.TryRemove(submissionId, out _);
}
