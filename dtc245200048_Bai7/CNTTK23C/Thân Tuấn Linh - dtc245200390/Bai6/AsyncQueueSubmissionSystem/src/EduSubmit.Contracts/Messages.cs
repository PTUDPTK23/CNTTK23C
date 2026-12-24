namespace EduSubmit.Contracts;

/// <summary>
/// Tên hàng đợi / exchange dùng chung giữa API (producer), Grading.Worker và Notification.Worker.
/// Đây là một nửa của "điểm hẹn"; nửa còn lại là các record thông điệp bên dưới.
/// </summary>
public static class MessagingNames
{
    /// <summary>Hàng đợi chấm bài — một hàng đợi, nhiều worker chia nhau (competing consumers).</summary>
    public const string GradingQueue = "edusubmit.grading.jobs";

    // BT4 — đề xuất fanout cho Bài 7: mỗi dịch vụ quan tâm có hàng đợi riêng.
    public const string EventsExchange = "edusubmit.events";
    public const string NotificationQueue = "edusubmit.notification.queue";
}

/// <summary>Máy khách → API · HTTP POST /api/submissions.</summary>
public sealed record SubmitAssignmentRequest(
    int AssignmentId,
    string StudentId,
    string AnswerText,
    int Priority = 1);

/// <summary>API → Grading.Worker · RabbitMQ. Thông điệp TỰ ĐỦ: worker chấm được không cần gọi ngược API.</summary>
public sealed record GradingJobMessage(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset SubmittedAt,
    int Priority = 1);

/// <summary>API → máy khách · HTTP 202 Accepted.</summary>
public sealed record SubmissionAcceptedResponse(
    int SubmissionId,
    string Status,
    string StatusUrl);

/// <summary>API → máy khách · HTTP GET 200 (Processing hoặc Graded kèm score/gradedBy).</summary>
public sealed record SubmissionStatusResponse(
    int SubmissionId,
    string Status,
    int? Score = null,
    string? GradedBy = null);

/// <summary>Lời giải mở rộng: Grading.Worker → API · PUT /api/submissions/{id}/result.</summary>
public sealed record GradeResultRequest(
    int Score,
    string GradedBy);

/// <summary>BT4 / Bài 7: sự kiện phát vào fanout exchange sau khi chấm xong.</summary>
public sealed record SubmissionGradedEvent(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string GradedBy,
    int Priority,
    DateTimeOffset GradedAt);
