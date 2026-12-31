using System.Collections.Concurrent;
using EduSubmit.Contracts;

namespace Submission.Api;

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<long, SubmissionStatusResponse> _submissions = new();
    private long _nextSubmissionId = 1000;

    public long Create(string statusUrlPrefix)
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId);
        var statusUrl = $"{statusUrlPrefix}/{submissionId}";
        _submissions[submissionId] = new SubmissionStatusResponse(
            submissionId,
            "Processing",
            null,
            statusUrl);
        return submissionId;
    }

    public SubmissionStatusResponse? Get(long submissionId)
    {
        return _submissions.TryGetValue(submissionId, out var status) ? status : null;
    }

    public void Remove(long submissionId)
    {
        _submissions.TryRemove(submissionId, out _);
    }
}
