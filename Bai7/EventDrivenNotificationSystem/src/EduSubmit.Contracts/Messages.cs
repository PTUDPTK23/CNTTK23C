namespace EduSubmit.Contracts;

public sealed record SubmitSubmissionRequest(
    int AssignmentId,
    string StudentId,
    string AnswerText);

public sealed record SubmissionAcceptedResponse(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string Status);

public sealed record GradingJobMessage(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset SubmittedAt);

/// <summary>Sự kiện: bài nộp đã được API nhận (BT1 - Analytics.Worker nghe sự kiện này).</summary>
public sealed record SubmissionReceivedEvent(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    DateTimeOffset ReceivedAt);

/// <summary>Sự kiện: bài nộp đã chấm xong. Chở đủ dữ liệu để bên nhận không phải hỏi lại API.</summary>
public sealed record SubmissionGradedEvent(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt);

/// <summary>DTO đẩy qua SignalR tới nhóm submission:{mã}.</summary>
public sealed record SubmissionNotification(
    int SubmissionId,
    string StudentId,
    int Score,
    string Status,
    DateTimeOffset GradedAt);

/// <summary>Trạng thái đọc lại qua GET :5200/api/submissions/{id} (luôn là Processing).</summary>
public sealed record SubmissionStatusResponse(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string Status,
    DateTimeOffset SubmittedAt);
