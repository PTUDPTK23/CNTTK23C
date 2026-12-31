using System.Text.Json.Serialization;

namespace EduSubmit.Contracts;

public static class MessagingNames
{
    public const string GradingQueue = "edusubmit.grading.jobs";
}

// BT1: Priority nằm ở CUỐI record, có giá trị mặc định = 1 để client/worker cũ vẫn chạy.
public sealed record SubmitAssignmentRequest(
    int AssignmentId,
    string StudentId,
    string AnswerText,
    int Priority = 1);

public sealed record GradingJobMessage(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset SubmittedAt,
    int Priority = 1);

public sealed record SubmissionAcceptedResponse(
    int SubmissionId,
    string Status,
    string StatusUrl);

public sealed record SubmissionStatusResponse(
    int SubmissionId,
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Score = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? GradedBy = null);

public sealed record GradingResultRequest(
    int Score,
    string GradedBy);
