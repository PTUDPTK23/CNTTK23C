namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200652";
    public static string Last4 => Mssv[^4..];
    public static string Tag => $"[{Mssv}]";
}

public static class MessagingNames
{
    public const string Exchange = "edusubmit.events";
    public const string SubmissionGraded = "submission.graded";
    public const string NotifyQueue = "edusubmit.notify.queue";
    public const string AuditQueue = "edusubmit.audit.queue";
}

public sealed record SubmissionGradedEvent(
    string EventId,
    string SubmissionId,
    string StudentId,
    string ProblemCode,
    int Score,
    string Verdict,
    string Version,
    DateTimeOffset GradedAt
);
