namespace Submission.GraphqlApi.Models;

/// <summary>
/// Đại diện cho một bài tập trong hệ thống EduSubmit.
/// </summary>
public sealed record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<Submission> Submissions);
