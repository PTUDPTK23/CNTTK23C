using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notification.Worker;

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

            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += async (_, eventArgs) =>
            {
                try
                {
                    var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
                    var message = JsonSerializer.Deserialize<GradingJobMessage>(json);
                    if (message is null)
                    {
                        await _channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            false,
                            false,
                            stoppingToken);
                        return;
                    }

                    _logger.LogInformation(
                        "Thông báo: SubmissionId={SubmissionId}, StudentId={StudentId}, Priority={Priority}",
                        message.SubmissionId,
                        message.StudentId,
                        message.Priority);
                    await _channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        false,
                        stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Không thể xử lý notification");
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
                "Notification.Worker đang nghe cùng queue {Queue}",
                MessagingNames.GradingQueue);
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Notification.Worker đang dừng.");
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
