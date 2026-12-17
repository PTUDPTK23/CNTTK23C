namespace EduSubmit.Contracts;

public static class EduSubmitQueues
{
    public const string GradingQueue = "edusubmit.grading.jobs";

}

public sealed record SubmitAssignmentRequest(
    string AssignmentId,
    string StudentId,
    string AnswerText);

public sealed record GradingJobMessage(
    int SubmissionId,
    string AssignmentId,
    string StudentId,
    string AnswerText,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionAcceptedResponse(
    int SubmissionId,
    string Status,
    string StatusUrl);

public sealed record SubmissionStatusResponse(
    int SubmissionId,
    string Status);
