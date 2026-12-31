namespace Submission.Api.Services;

public interface ISubmissionService
{
    Task<int> CreateAsync(CreateSubmissionRequest request, CancellationToken cancellationToken);
    Task<SubmissionResponse?> GetByIdAsync(int submissionId, CancellationToken cancellationToken);
}
