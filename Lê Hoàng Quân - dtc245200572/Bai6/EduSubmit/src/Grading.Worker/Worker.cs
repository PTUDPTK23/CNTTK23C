using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Grading.Worker;

public sealed class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private IConnection? _connection;
    private IChannel? _channel;

    public Worker(ILogger<Worker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "Grading-Worker";
        var hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";
        var delaySeconds = int.TryParse(
            Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"),
            out var configuredDelay) && configuredDelay >= 0
            ? configuredDelay
            : 2;

        var factory = new ConnectionFactory
        {
            HostName = hostName,
            UserName = "guest",
            Password = "guest",
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await _channel.QueueDeclareAsync(
            MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);
        await _channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
                var job = JsonSerializer.Deserialize<GradingJobMessage>(json);
                if (job is null)
                {
                    _logger.LogError("[{Worker}] Thong diep khong hop le", workerName);
                    await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, false);
                    return;
                }

                if (job.SubmissionId <= 0 ||
                    string.IsNullOrWhiteSpace(job.StudentId) ||
                    string.IsNullOrWhiteSpace(job.AssignmentId) ||
                    string.IsNullOrWhiteSpace(job.AnswerText) ||
                    job.Priority is < 1 or > 3)
                {
                    _logger.LogError("[{Worker}] Du lieu bai nop khong hop le", workerName);
                    await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, false);
                    return;
                }

                _logger.LogInformation(
                    "[{Worker}] Bat dau cham SubmissionId={SubmissionId}, StudentId={StudentId}, Priority={Priority}",
                    workerName, job.SubmissionId, job.StudentId, job.Priority);

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                var score = CalculateScore(job.AnswerText);

                await _channel.BasicAckAsync(eventArgs.DeliveryTag, false);
                _logger.LogInformation(
                    "[{Worker}] Da cham SubmissionId={SubmissionId}, StudentId={StudentId}, Priority={Priority}, Score={Score}",
                    workerName, job.SubmissionId, job.StudentId, job.Priority, score);
            }
            catch (OperationCanceledException)
            {
                await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, true);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "[{Worker}] JSON loi vinh vien", workerName);
                await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[{Worker}] Loi tam thoi, requeue thong diep", workerName);
                await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, true);
            }
        };

        await _channel.BasicConsumeAsync(
            MessagingNames.GradingQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("[{Worker}] Dang lang nghe queue {Queue}", workerName, MessagingNames.GradingQueue);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    private static int CalculateScore(string answerText)
    {
        var length = answerText.Length;
        if (length >= 80) return 10;
        if (length >= 40) return 8;
        if (length >= 12) return 6;
        return 3;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
            await _channel.CloseAsync(cancellationToken);
        if (_connection is not null)
            await _connection.CloseAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}
