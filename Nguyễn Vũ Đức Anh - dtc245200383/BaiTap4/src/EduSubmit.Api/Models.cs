namespace EduSubmit.Api;

public sealed record Assignment(int Id, string Title, string Description);
public sealed record Submission(Guid Id, int AssignmentId, string StudentCode, string RepositoryUrl, string Status, DateTimeOffset ReceivedAt);
public sealed record CreateSubmissionRequest(int AssignmentId, string StudentCode, string RepositoryUrl);
public sealed record GraphQlRequest(string Query, Dictionary<string, object?>? Variables);
public sealed record GraphQlError(string Message);
