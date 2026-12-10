
namespace Submission.GrpcApi.Models;

public class SubmissionRequest
{
    public string AssignmentId { get; set; } = string.Empty;

    public string StudentId { get; set; } = string.Empty;

    public string AnswerText { get; set; } = string.Empty;
}
