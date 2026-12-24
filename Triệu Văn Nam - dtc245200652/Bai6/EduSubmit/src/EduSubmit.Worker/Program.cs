using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);

var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "Grader-1";
var rabbitHost = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";

builder.Services.AddSingleton(new GraderOptions(workerName, rabbitHost));
builder.Services.AddHostedService<GradingWorker>();

var host = builder.Build();
await host.RunAsync();

internal sealed record GraderOptions(string WorkerName, string HostName);

internal sealed class GradingWorker(
    GraderOptions options,
    ILogger<GradingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = options.HostName };

        await using var connection = await factory.CreateConnectionAsync($"EduSubmit-{options.WorkerName}", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: EduSubmitQueues.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var raw = Encoding.UTF8.GetString(ea.Body.Span);
            try
            {
                var sub = JsonSerializer.Deserialize<SubmissionMessage>(raw);
                if (sub is null || string.IsNullOrWhiteSpace(sub.SubmissionId))
                {
                    logger.LogWarning("[{Worker}] Bai nop khong hop le, NACK (requeue: false)", options.WorkerName);
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                    return;
                }

                if (sub.SourceCode.Contains("RETRY_ME", StringComparison.OrdinalIgnoreCase))
                {
                    logger.LogWarning("[{Worker}] Gap loi tam thoi khi cham {SubId} ({Student}), NACK (requeue: true)",
                        options.WorkerName, sub.SubmissionId, sub.StudentCode);
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
                    return;
                }

                logger.LogInformation("[{Worker}] Dang cham bai {SubId} - SV {Student} - Mon {Assignment}",
                    options.WorkerName, sub.SubmissionId, sub.StudentCode, sub.AssignmentCode);

                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);

                var score = sub.SourceCode.Length > 20 ? 9 : 7;
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                logger.LogInformation("[{Worker}] Hoan tat & ACK {SubId} -> Diem: {Score}/10",
                    options.WorkerName, sub.SubmissionId, score);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "[{Worker}] Payload JSON loi, NACK (requeue: false)", options.WorkerName);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[{Worker}] Loi ngoai le khi cham bai, NACK (requeue: true)", options.WorkerName);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: EduSubmitQueues.GradingQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("[{Worker}] Dang cho bai nop tai queue '{Queue}' ({Host})...",
            options.WorkerName, EduSubmitQueues.GradingQueue, options.HostName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}