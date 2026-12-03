namespace Submission.GraphqlApi.Models;

/// <summary>
/// Đại diện cho một lượt nộp bài tập của sinh viên trong EduSubmit.
/// </summary>
public sealed record Submission(string StudentCode, string Status);
