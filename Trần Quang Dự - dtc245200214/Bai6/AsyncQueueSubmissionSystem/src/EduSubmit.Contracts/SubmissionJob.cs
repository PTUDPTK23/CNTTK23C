namespace EduSubmit.Contracts;

public sealed record SubmissionJob(
    string SubmissionId,
    string StudentId,
    string AssignmentId,
    string Content,
    DateTimeOffset SubmittedAt);

public static class QueueNames
{
    public const string SubmissionQueue = "edusubmit.grading.queue";
}