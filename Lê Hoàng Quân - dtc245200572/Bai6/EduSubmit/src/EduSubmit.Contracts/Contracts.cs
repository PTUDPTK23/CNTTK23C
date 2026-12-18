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
    int SubmissionId,
    string StudentId,
    string AssignmentId,
    string AnswerText,
    int Priority = 1);

public record SubmissionAcceptedResponse(
    int SubmissionId,
    string Status,
    string StatusUrl);

public record SubmissionStatusResponse(
    int SubmissionId,
    string Status,
    int? Score = null);
