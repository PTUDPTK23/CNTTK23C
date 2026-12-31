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

        try
        {
            await publisher.PublishAsync(job, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // BT3 (Phan 5): khong gui duoc job (RabbitMQ tat / chua san sang) -> danh dau bai Failed, tra 503
            _submissions[id] = new SubmissionResponse(StudentInfo.Mssv, id, "Failed");
            logger.LogError(
                exception,
                "{StudentTag} SubmissionId {SubmissionId} marked {Status}: could not publish grading job (RabbitMQ unavailable)",
                StudentInfo.Tag,
                id,
                "Failed");
            throw new GradingJobPublishException(id, exception.Message, exception);
        }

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

public sealed class GradingJobPublishException(int submissionId, string reason, Exception innerException)
    : Exception($"Khong gui duoc job cham bai cho SubmissionId {submissionId} (RabbitMQ chua san sang). Ly do: {reason}", innerException)
{
    public int SubmissionId { get; } = submissionId;
}
