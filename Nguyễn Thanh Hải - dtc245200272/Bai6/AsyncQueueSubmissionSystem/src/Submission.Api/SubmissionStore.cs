using System.Collections.Concurrent;

namespace Submission.Api;

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, string> _submissions = new();
    private int _lastId;

    public int Create()
    {
        var id = Interlocked.Increment(ref _lastId);
        _submissions[id] = "Processing";
        return id;
    }

    public string? GetStatus(int submissionId) =>
        _submissions.TryGetValue(submissionId, out var status) ? status : null;

    public void SetStatus(int submissionId, string status) =>
        _submissions[submissionId] = status;
}
