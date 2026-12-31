using System.Collections.Concurrent;

namespace EduSubmit.Contracts;

public static class EduSubmitQueues
{
    public const string GradingQueue = "edusubmit.grading.queue";
}

public enum GradingStatus
{
    Queued,
    Grading,
    Completed,
    Failed
}

public sealed record SubmissionMessage(
    string SubmissionId,
    string StudentCode,
    string AssignmentCode,
    string SourceCode,
    DateTimeOffset SubmittedAtUtc);

public sealed record SubmissionRecord(
    string SubmissionId,
    string StudentCode,
    string AssignmentCode,
    GradingStatus Status,
    int? Score,
    string? Feedback,
    DateTimeOffset UpdatedAtUtc);

public sealed record CreateSubmissionRequest(
    string StudentCode,
    string AssignmentCode,
    string SourceCode);

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<string, SubmissionRecord> _records = new();

    public SubmissionRecord UpsertQueued(SubmissionMessage message)
    {
        var record = new SubmissionRecord(
            message.SubmissionId,
            message.StudentCode,
            message.AssignmentCode,
            GradingStatus.Queued,
            null,
            "Da xep hang cho cham bai.",
            message.SubmittedAtUtc);

        _records[message.SubmissionId] = record;
        return record;
    }

    public bool TryMarkGrading(string submissionId, out SubmissionRecord? updated)
    {
        if (_records.TryGetValue(submissionId, out var current))
        {
            updated = current with
            {
                Status = GradingStatus.Grading,
                Feedback = "Worker dang cham bai...",
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            _records[submissionId] = updated;
            return true;
        }

        updated = null;
        return false;
    }

    public void MarkCompleted(string submissionId, int score, string feedback)
    {
        if (_records.TryGetValue(submissionId, out var current))
        {
            _records[submissionId] = current with
            {
                Status = GradingStatus.Completed,
                Score = score,
                Feedback = feedback,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
        }
    }

    public void MarkFailed(string submissionId, string feedback)
    {
        if (_records.TryGetValue(submissionId, out var current))
        {
            _records[submissionId] = current with
            {
                Status = GradingStatus.Failed,
                Feedback = feedback,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
        }
    }

    public SubmissionRecord? Get(string submissionId)
        => _records.TryGetValue(submissionId, out var record) ? record : null;

    public IReadOnlyCollection<SubmissionRecord> GetAll()
        => _records.Values.OrderByDescending(x => x.UpdatedAtUtc).ToArray();
}