using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Grading.Worker;

public sealed class GradingWorker(
    IConnection connection,
    IConfiguration configuration,
    ILogger<GradingWorker> logger) : BackgroundService
{
    private readonly int _delaySeconds = configuration.GetValue("Worker:DelaySeconds", 2);
    private readonly ushort _prefetchCount = configuration.GetValue<ushort>("Worker:PrefetchCount", 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.SubmissionQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: _prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            SubmissionJob? job = null;
            try
            {
                job = JsonSerializer.Deserialize<SubmissionJob>(Encoding.UTF8.GetString(ea.Body.Span));
            }
            catch
            {
                job = null;
            }

            if (job is null || string.IsNullOrWhiteSpace(job.StudentId) || string.IsNullOrWhiteSpace(job.AssignmentId))
            {
                logger.LogWarning("Bai nop khong hop le -> nack (requeue=false)");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            if (job.Content.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("Bai {Id} gap loi tam thoi -> nack (requeue=true)", job.SubmissionId);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
                return;
            }

            logger.LogInformation("Cham bai {Id} (SV: {Student}, Bai: {Assignment}) trong {Delay}s...",
                job.SubmissionId, job.StudentId, job.AssignmentId, _delaySeconds);
            await Task.Delay(TimeSpan.FromSeconds(_delaySeconds), stoppingToken);

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            logger.LogInformation("Da cham xong {Id} -> ack", job.SubmissionId);
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.SubmissionQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}