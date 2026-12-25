namespace EduSubmit.Contracts;

public static class EduSubmitTopology
{
    public const string Exchange = "edusubmit.events";
    public const string SubmissionSubmitted = "submission.submitted";
    public const string SubmissionGraded = "submission.graded";
    public const string SubmissionFailed = "submission.failed";
    public const string GradingQueue = "grading.worker.queue";
    public const string NotificationQueue = "notification.api.queue";
}

public sealed record SubmissionRequest(
    string StudentId,
    string AssignmentId,
    string? FileName);

public sealed record SubmissionSubmittedEvent(
    string EventId,
    string SubmissionId,
    string StudentId,
    string AssignmentId,
    string FileName,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionGradedEvent(
    string EventId,
    string SubmissionId,
    string StudentId,
    string AssignmentId,
    double Score,
    string Feedback,
    DateTimeOffset GradedAt);