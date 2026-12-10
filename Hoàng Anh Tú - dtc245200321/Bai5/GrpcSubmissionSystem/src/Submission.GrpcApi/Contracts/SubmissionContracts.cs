namespace Submission.GrpcApi.Contracts;

public sealed record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);

public sealed record SubmissionResult(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Feedback,
    string Grader);

public sealed record HistoryResult(string StudentId, IReadOnlyList<HistoryRecord> Records);

public sealed record HistoryRecord(
    int SubmissionId,
    int AssignmentId,
    int Score,
    string Feedback,
    DateTime GradedAtUtc);
