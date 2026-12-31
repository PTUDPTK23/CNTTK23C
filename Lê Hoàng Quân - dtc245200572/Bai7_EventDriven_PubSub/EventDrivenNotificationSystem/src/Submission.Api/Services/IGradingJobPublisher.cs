using EventDrivenNotificationSystem.Contracts;

namespace Submission.Api.Services;

public interface IGradingJobPublisher
{
    Task PublishAsync(SubmissionGradingJob job, CancellationToken cancellationToken);
}
