using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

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
        var hostname = _configuration["RabbitMQ:HostName"]
                       ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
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
                QueueNames.TaskQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            await _channel.BasicQosAsync(
                prefetchSize: 0,
                prefetchCount: 5,
                global: false,
                cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += async (_, eventArgs) =>
            {
                try
                {
                    var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
                    TaskMessage? message = null;

                    try
                    {
                        message = JsonSerializer.Deserialize<TaskMessage>(json);
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError(ex, "JSON không hợp lệ: DeliveryTag={DeliveryTag}", eventArgs.DeliveryTag);
                    }

                    if (message is null)
                    {
                        await _channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            multiple: false,
                            requeue: false,
                            stoppingToken);
                        return;
                    }

                    if (message.TaskName.StartsWith("retry:", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning("Lỗi tạm thời, trả message về queue: {TaskId}", message.TaskId);
                        await _channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            multiple: false,
                            requeue: true,
                            stoppingToken);
                        return;
                    }

                    if (message.TaskName.StartsWith("invalid:", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogError("Thông điệp lỗi vĩnh viễn: {TaskId}", message.TaskId);
                        await _channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            multiple: false,
                            requeue: false,
                            stoppingToken);
                        return;
                    }

                    await Task.Delay(TimeSpan.FromMilliseconds(300), stoppingToken);
                    _logger.LogInformation(
                        "Đã xử lý {TaskName} | TaskId={TaskId} | Priority={Priority}",
                        message.TaskName,
                        message.TaskId,
                        message.Priority);

                    await _channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    await _channel.BasicNackAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: true,
                        stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi xử lý, trả message về queue để thử lại");
                    await _channel.BasicNackAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: true,
                        stoppingToken);
                }
            };

            await _channel.BasicConsumeAsync(
                QueueNames.TaskQueue,
                autoAck: false,
                consumer: consumer,
                cancellationToken: stoppingToken);

            _logger.LogInformation("TaskProcessor đang nghe queue {Queue}", QueueNames.TaskQueue);

            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("TaskProcessor đang dừng.");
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
