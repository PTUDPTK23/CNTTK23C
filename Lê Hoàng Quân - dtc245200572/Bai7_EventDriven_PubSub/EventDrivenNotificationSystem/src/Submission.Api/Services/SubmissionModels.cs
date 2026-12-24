using System.ComponentModel.DataAnnotations;

namespace Submission.Api.Services;

public sealed record CreateSubmissionRequest
{
    [Required, MinLength(1)]
    public required string AssignmentId { get; init; }

    [Required, MinLength(1)]
    public required string StudentId { get; init; }

    [Required, MinLength(1)]
    public required string Content { get; init; }
}

public sealed record SubmissionResponse(
    string Mssv,
    int SubmissionId,
    string Status);
