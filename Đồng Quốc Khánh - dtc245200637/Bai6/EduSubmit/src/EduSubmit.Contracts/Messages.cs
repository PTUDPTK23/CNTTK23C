namespace EduSubmit.Contracts;

public static class MessagingNames
{
    public const string GradingQueue = "edusubmit.grading.jobs";
}

public record SubmitAssignmentRequest(
    string StudentId,
    string AssignmentId,
    string AnswerText,
    int Priority = 1);

public record GradingJobMessage(
    long SubmissionId,
    string StudentId,
    string AssignmentId,
    string AnswerText,
    DateTimeOffset SubmittedAt,
    int Priority = 1);

public record SubmissionAcceptedResponse(
    long SubmissionId,
    string Status,
    string StatusUrl);

public record SubmissionStatusResponse(
    long SubmissionId,
    string Status,
    int? Score,
    string StatusUrl);
