namespace EduSubmit.Contracts;

public static class BrokerNames
{
    public const string Exchange = "edusubmit.events";
    public const string GradingQueue = "edusubmit.grading.queue";
    public const string NotificationQueue = "edusubmit.notification.queue";
}

public static class RoutingKeys
{
    public const string SubmissionCreated = "submission.created";
    public const string SubmissionGraded = "submission.graded";
}

public sealed record SubmissionCreatedEvent(
    string EventId,
    int SubmissionId,
    string StudentId,
    string AssignmentName,
    DateTimeOffset CreatedAt);

public sealed record SubmissionGradedEvent(
    string EventId,
    int SubmissionId,
    string StudentId,
    double Score,
    string Status,
    DateTimeOffset GradedAt);