using System.Net.Http.Json;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Grading.Worker;

public class Worker(
    ILogger<Worker> logger,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = configuration["RabbitMq:HostName"] ?? "localhost";
        var workerName = configuration["RabbitMq:WorkerName"] ?? "Grading-Worker-1";
        var apiBaseUrl = configuration["Api:BaseUrl"] ?? "http://localhost:5000";
        var delaySeconds = int.TryParse(configuration["RabbitMq:DelaySeconds"], out var d) ? d : 2;

        var httpClient = httpClientFactory.CreateClient();
        httpClient.BaseAddress = new Uri(apiBaseUrl);

        var factory = new ConnectionFactory
        {
            HostName = hostName,
            UserName = configuration["RabbitMq:UserName"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        };

        logger.LogInformation("{WorkerName} dang ket noi RabbitMQ tai {HostName}", workerName, hostName);

        await using var connection = await factory.CreateConnectionAsync(workerName, stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.SubmissionQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var message = JsonSerializer.Deserialize<SubmissionMessage>(eventArgs.Body.Span);
                if (message is null)
                {
                    await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                    return;
                }

                var redeliveredFlag = eventArgs.Redelivered ? " GIAO LAI" : "";
                logger.LogInformation(
                    "{WorkerName} nhan Submission {SubmissionId}, StudentId: {StudentId}, Priority: {Priority}{RedeliveredFlag} (cham {Delay}s)",
                    workerName, message.SubmissionId, message.StudentId, message.Priority, redeliveredFlag, delaySeconds);

                // PT1: truy cap truc tiep AnswerText.Trim() de nem NullReferenceException truoc ACK
                var answerLength = message.AnswerText.Trim().Length;

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);

                var score = answerLength >= 80 ? 10
                    : answerLength >= 40 ? 8
                    : answerLength >= 12 ? 6
                    : 3;

                var result = new SubmissionResult(
                    message.SubmissionId,
                    message.StudentId,
                    score,
                    $"Do dai cau tra loi: {answerLength} ky tu.",
                    DateTimeOffset.UtcNow);

                var response = await httpClient.PostAsJsonAsync(
                    $"/api/submissions/{message.SubmissionId}/result",
                    result,
                    stoppingToken);

                response.EnsureSuccessStatusCode();

                logger.LogInformation(
                    "{WorkerName} da cap nhat ket qua Submission {SubmissionId}. Score: {Score}",
                    workerName, message.SubmissionId, score);

                await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (NullReferenceException ex)
            {
                // Khong ACK/NACK de minh hoa PT1: thong diep bi ket o Unacked = 1
                logger.LogError(ex, "{WorkerName}: LOI AnswerText bi null -> chua ACK, giu Unacked = 1", workerName);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "{WorkerName}: Message khong hop le, NACK requeue=false", workerName);
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                logger.LogInformation("{WorkerName} dang dung (chua ACK, broker se giao lai).", workerName);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "{WorkerName}: Loi xu ly, NACK requeue=true", workerName);
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.SubmissionQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("{WorkerName} dang lang nghe Queue {QueueName}", workerName, QueueNames.SubmissionQueue);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("{WorkerName} da dung.", workerName);
        }
    }
}