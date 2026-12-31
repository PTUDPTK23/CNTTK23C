namespace EduSubmit.Contracts;

public static class MessagingNames
{
    public const string GradingQueue = "edusubmit.grading.jobs";
    public const string SubmissionEventsExchange = "edusubmit.submission.events";
    public const string SubmissionReceivedRoutingKey = "submission.received";
    public const string SubmissionGradedRoutingKey = "submission.graded";
    public const string NotificationQueue = "edusubmit.notifications.submission-graded";

    // Bài tập 1 (BT1): Analytics.Worker nghe cả hai sự kiện bằng hàng đợi riêng
    public const string AnalyticsQueue = "edusubmit.analytics.submission-events";
}

public static class SubmissionGroups
{
    public static string ForSubmission(int id) => $"submission:{id}";
}
