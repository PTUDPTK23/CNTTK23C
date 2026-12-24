using System.Collections.Concurrent;

namespace Submission.Api;

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, string> _submissions = new();
    private int _nextId;

    public int Create()
    {
        var id = Interlocked.Increment(ref _nextId);
        _submissions[id] = "Processing";
        return id;
    }

    public string? GetStatus(int id)
    {
        return _submissions.TryGetValue(id, out var status)
            ? status
            : null;
    }
}