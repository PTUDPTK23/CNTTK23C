using System.Collections.Concurrent;

namespace Submission.Api;

public sealed record SubmissionState(string Status, int Priority, int? Score, string? GradedBy);

public sealed class SubmissionStore
{
    private int _lastId = 1000;
    private readonly ConcurrentDictionary<int, SubmissionState> _items = new();

    public int CreateProcessingSubmission(int priority)
    {
        var id = Interlocked.Increment(ref _lastId);
        _items[id] = new SubmissionState("Processing", priority, null, null);
        return id;
    }

    public SubmissionState? Get(int id) => _items.TryGetValue(id, out var state) ? state : null;

    public bool MarkGraded(int id, int score, string gradedBy)
    {
        while (true)
        {
            if (!_items.TryGetValue(id, out var current))
            {
                return false;
            }

            // Idempotent: thông điệp có thể được giao lại (at-least-once), giữ kết quả chấm đầu tiên.
            if (current.Status == "Graded")
            {
                return true;
            }

            var updated = current with { Status = "Graded", Score = score, GradedBy = gradedBy };
            if (_items.TryUpdate(id, updated, current))
            {
                return true;
            }
        }
    }

    public IReadOnlyList<(int Id, SubmissionState State)> All() =>
        _items.Select(pair => (pair.Key, pair.Value)).OrderBy(item => item.Key).ToList();

    public void Remove(int id) => _items.TryRemove(id, out _);
}
