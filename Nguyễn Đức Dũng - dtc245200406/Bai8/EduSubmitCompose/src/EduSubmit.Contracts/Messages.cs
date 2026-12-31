namespace EduSubmit.Contracts;

public static class MessagingNames
{
    public const string GradingQueue = "edusubmit.grading.jobs";
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string SubmissionReceivedRoutingKey = "submission.received";
    public const string SubmissionGradedRoutingKey = "submission.graded";
    public const string NotificationQueue = "edusubmit.notifications.submission-graded";
    public const string AnalyticsQueue = "edusubmit.analytics.submission-events";
}

// Yeu cau nop bai tu may khach (REST)
public sealed record SubmitRequest(int AssignmentId, string StudentId, string AnswerText);

public sealed record SubmissionAcceptedResponse(int SubmissionId, string Status);

// Job trong hang doi cong viec (Bai 6 giu nguyen)
public sealed record GradingJobMessage(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset SubmittedAt);

// Su kien phat ra exchange edusubmit.submission.events
public sealed record SubmissionReceivedEvent(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    DateTimeOffset ReceivedAt);

public sealed record SubmissionGradedEvent(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt);

// Thong bao day toi may khach qua SignalR
public sealed record SubmissionNotification(
    int SubmissionId,
    string StudentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt);

public static class SubmissionGroups
{
    public static string ForSubmission(int id) => $"submission:{id}";
}
