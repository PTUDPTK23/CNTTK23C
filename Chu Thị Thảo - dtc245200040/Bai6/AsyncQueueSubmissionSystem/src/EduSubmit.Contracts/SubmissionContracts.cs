namespace EduSubmit.Contracts;

public static class QueueNames
{
    public const string SubmissionQueue = "edu.submission.queue";
}

public sealed record SubmissionMessage(
    string SubmissionId,
    string AssignmentId,
    string StudentId,
    string AnswerText,
    int Priority,
    DateTimeOffset SubmittedAt);

public sealed record SubmissionResult(
    string SubmissionId,
    string StudentId,
    int Score,
    string Feedback,
    DateTimeOffset GradedAt);

public static class SubmissionStatus
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}