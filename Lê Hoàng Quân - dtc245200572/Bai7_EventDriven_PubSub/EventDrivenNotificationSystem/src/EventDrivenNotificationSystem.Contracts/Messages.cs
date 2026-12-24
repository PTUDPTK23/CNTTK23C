namespace EventDrivenNotificationSystem.Contracts;

public static class MessagingNames
{
    public const string GradingQueue = "edusubmit.grading.jobs";
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string SubmissionGradedRoutingKey = "submission.graded";
    public const string NotificationQueue = "edusubmit.notifications.submission-graded";
}

public sealed record SubmissionGradingJob(
    int SubmissionId,
    string AssignmentId,
    string StudentId,
    string Content,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionGradedEvent(
    int SubmissionId,
    string AssignmentId,
    string StudentId,
    decimal Score,
    string Status,
    DateTimeOffset GradedAt);

public sealed record SubmissionNotification(
    int SubmissionId,
    string StudentId,
    decimal Score,
    string Status,
    DateTimeOffset GradedAt);
