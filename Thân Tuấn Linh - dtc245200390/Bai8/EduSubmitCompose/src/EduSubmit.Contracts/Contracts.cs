namespace EduSubmit.Contracts;

// ---- Hợp đồng dữ liệu dùng chung giữa các tiến trình EduSubmit ----
public sealed record SubmissionRequest(int AssignmentId, string StudentId, string AnswerText);

public sealed record SubmissionStatus(int SubmissionId, string Status);

public sealed record GradingJob(int SubmissionId, int AssignmentId, string StudentId, string AnswerText);

public sealed record SubmissionGraded(int SubmissionId, string StudentId, int AssignmentId, int Score, string Status, DateTimeOffset GradedAt);

public static class RabbitTopology
{
    public const string Exchange = "edusubmit.submission.events";
    public const string GradingQueue = "edusubmit.grading.jobs";
    public const string NotificationQueue = "edusubmit.notification.events";
    public const string SubmissionCreatedKey = "submission.created";
    public const string SubmissionGradedKey = "submission.graded";
}
