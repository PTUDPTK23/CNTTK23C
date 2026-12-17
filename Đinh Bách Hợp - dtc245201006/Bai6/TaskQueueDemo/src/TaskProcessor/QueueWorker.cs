using Microsoft.Extensions.Hosting;

namespace TaskProcessor;

public sealed class QueueWorker : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.CompletedTask;
}