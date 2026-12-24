using System.Collections.Concurrent;
using EventDrivenNotificationSystem.Contracts;

namespace Submission.Api.Services;

public sealed class SubmissionService(
    IGradingJobPublisher publisher,
    ILogger<SubmissionService> logger) : ISubmissionService
{
    private readonly ConcurrentDictionary<int, SubmissionResponse> _submissions = new();
    private int _lastCreatedSubmissionId = StudentInfo.SubmissionIdBase;

    public async Task<int> CreateAsync(
        CreateSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _lastCreatedSubmissionId);
        var job = new SubmissionGradingJob(
            id,
            request.AssignmentId,
            request.StudentId,
            request.Content,
            DateTimeOffset.UtcNow);

        await publisher.PublishAsync(job, cancellationToken);

        _submissions[id] = new SubmissionResponse(StudentInfo.Mssv, id, "Processing");
        logger.LogInformation(
            "{StudentTag} SubmissionId {SubmissionId} accepted with status {Status}",
            StudentInfo.Tag,
            id,
            "Processing");
        return id;
    }

    public Task<SubmissionResponse?> GetByIdAsync(
        int submissionId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _submissions.TryGetValue(submissionId, out var response);
        return Task.FromResult(response);
    }
}
