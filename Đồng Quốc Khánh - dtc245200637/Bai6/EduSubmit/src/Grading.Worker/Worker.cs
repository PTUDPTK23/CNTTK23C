using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Grading.Worker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IConfiguration _configuration;
    private IConnection? _connection;
    private IChannel? _channel;

    public Worker(ILogger<Worker> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerName = Environment.GetEnvironmentVariable("WORKER_NAME")
                         ?? _configuration["WORKER_NAME"]
                         ?? "GradingWorker";
        var delaySeconds = int.TryParse(
            Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS")
            ?? _configuration["GRADING_DELAY_SECONDS"],
            out var configuredDelay)
            ? configuredDelay
            : 2;
        var hostname = Environment.GetEnvironmentVariable("RABBITMQ_HOST")
                       ?? _configuration["RabbitMQ:HostName"]
                       ?? "localhost";

        var factory = new ConnectionFactory
        {
            HostName = hostname,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
        };

        try
        {
            _connection = await factory.CreateConnectionAsync(stoppingToken);
            _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

            await _channel.QueueDeclareAsync(
                MessagingNames.GradingQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);
            await _channel.BasicQosAsync(
                prefetchSize: 0,
                prefetchCount: 1,
                global: false,
                cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += async (_, eventArgs) =>
            {
                try
                {
                    var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
                    GradingJobMessage? message;

                    try
                    {
                        message = JsonSerializer.Deserialize<GradingJobMessage>(json);
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogWarning(ex, "[{WorkerName}] JSON không hợp lệ. NACK requeue=false.", workerName);
                        await _channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            false,
                            false,
                            stoppingToken);
                        return;
                    }

                    if (message is null
                        || message.SubmissionId <= 0
                        || string.IsNullOrWhiteSpace(message.StudentId)
                        || message.AnswerText is null
                        || message.Priority is < 1 or > 3)
                    {
                        _logger.LogWarning(
                            "[{WorkerName}] Message không hợp lệ. NACK requeue=false.",
                            workerName);
                        await _channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            false,
                            false,
                            stoppingToken);
                        return;
                    }

                    _logger.LogInformation(
                        "[{WorkerName}] Bắt đầu chấm SubmissionId={SubmissionId}, StudentId={StudentId}, Priority={Priority}",
                        workerName,
                        message.SubmissionId,
                        message.StudentId,
                        message.Priority);

                    await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, delaySeconds)), stoppingToken);

                    var answerLength = message.AnswerText.Length;
                    var score = answerLength >= 80 ? 10
                        : answerLength >= 40 ? 8
                        : answerLength >= 12 ? 6
                        : 3;

                    _logger.LogInformation(
                        "[{WorkerName}] Kết quả: SubmissionId={SubmissionId}, StudentId={StudentId}, Priority={Priority}, Score={Score}",
                        workerName,
                        message.SubmissionId,
                        message.StudentId,
                        message.Priority,
                        score);

                    await _channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        false,
                        stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    await _channel.BasicNackAsync(
                        eventArgs.DeliveryTag,
                        false,
                        true,
                        CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[{WorkerName}] Lỗi tạm thời, NACK requeue=true.", workerName);
                    await _channel.BasicNackAsync(
                        eventArgs.DeliveryTag,
                        false,
                        true,
                        stoppingToken);
                }
            };

            await _channel.BasicConsumeAsync(
                MessagingNames.GradingQueue,
                autoAck: false,
                consumer: consumer,
                cancellationToken: stoppingToken);

            _logger.LogInformation(
                "[{WorkerName}] Đang nghe queue {Queue}",
                workerName,
                MessagingNames.GradingQueue);

            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("[{WorkerName}] Worker đang dừng.", workerName);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync(cancellationToken);
        }

        if (_connection is not null)
        {
            await _connection.CloseAsync(cancellationToken);
        }

        await base.StopAsync(cancellationToken);
    }
}
