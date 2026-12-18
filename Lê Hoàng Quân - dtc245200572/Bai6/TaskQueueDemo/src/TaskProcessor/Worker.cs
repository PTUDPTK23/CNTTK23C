using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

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
        var hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";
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
            QueueNames.TaskQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: null, cancellationToken: stoppingToken);
        await _channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(eventArgs.Body.ToArray());
                var message = JsonSerializer.Deserialize<TaskMessage>(json);
                if (message is null)
                {
                    _logger.LogError("Thong diep khong hop le: JSON deserialize tra ve null");
                    await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, false);
                    return;
                }

                if (string.IsNullOrWhiteSpace(message.TaskName))
                {
                    _logger.LogError("Thong diep loi vinh vien: TaskName trong");
                    await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, false);
                    return;
                }

                _logger.LogInformation("Dang xu ly {TaskName} (Id={TaskId}, Priority={Priority})",
                    message.TaskName, message.TaskId, message.Priority);
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                await _channel.BasicAckAsync(eventArgs.DeliveryTag, false);
                _logger.LogInformation("Da xu ly thanh cong va ACK {TaskId}", message.TaskId);
            }
            catch (OperationCanceledException)
            {
                await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, true);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "JSON loi vinh vien");
                await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Loi tam thoi, requeue thong diep");
                await _channel.BasicNackAsync(eventArgs.DeliveryTag, false, true);
            }
        };

        await _channel.BasicConsumeAsync(
            QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Dang dong channel va connection RabbitMQ...");
        if (_channel is not null)
            await _channel.CloseAsync(cancellationToken);
        if (_connection is not null)
            await _connection.CloseAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}
