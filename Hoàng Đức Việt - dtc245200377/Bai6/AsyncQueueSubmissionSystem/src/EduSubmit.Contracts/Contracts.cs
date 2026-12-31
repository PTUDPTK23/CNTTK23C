namespace EduSubmit.Contracts;

public record SubmitAssignmentRequest(
    string StudentId,
    string AssignmentCode,
    string AnswerText,
    int Priority = 1);

public record GradingJobMessage(
    int SubmissionId,
    string StudentId,
    string AssignmentCode,
    string AnswerText,
    DateTimeOffset SubmittedAt,
    int Priority = 1);

public record SubmissionAcceptedResponse(
    int SubmissionId,
    string Status,
    string StatusUrl,
    DateTimeOffset SubmittedAt);

public record SubmissionStatusResponse(
    int SubmissionId,
    string StudentId,
    string AssignmentCode,
    string Status,
    DateTimeOffset SubmittedAt);
