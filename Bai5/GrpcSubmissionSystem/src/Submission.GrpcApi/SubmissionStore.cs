using System.Collections.Concurrent;

namespace Submission.GrpcApi;

// Luu ket qua trong bo nho de GET lai duoc; ma bai tang dan 1001, 1002...
public sealed class SubmissionStore
{
    private int _lastId = 1001;
    private readonly ConcurrentDictionary<int, SubmissionResult> _items = new();

    public int NextId() => Interlocked.Increment(ref _lastId);

    public void Save(SubmissionResult result) => _items[result.SubmissionId] = result;

    public SubmissionResult? Find(int submissionId)
        => _items.TryGetValue(submissionId, out var result) ? result : null;
}
