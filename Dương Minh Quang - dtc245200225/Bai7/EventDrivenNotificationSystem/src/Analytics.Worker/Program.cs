using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using static EduSubmit.Contracts.MessagingNames;

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost",
    ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
};
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(SubmissionEventsExchange, ExchangeType.Topic, true, false);
await channel.QueueDeclareAsync(AnalyticsQueue, true, false, false);
foreach (var key in new[] { SubmissionReceivedRoutingKey, SubmissionGradedRoutingKey })
    await channel.QueueBindAsync(AnalyticsQueue, SubmissionEventsExchange, key);

var received = new HashSet<int>();
var graded = new HashSet<int>();
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    var body = Encoding.UTF8.GetString(delivery.Body.Span);
    try
    {
        using var doc = JsonDocument.Parse(body);
        var id = doc.RootElement.GetProperty("SubmissionId").GetInt32();
        var seen = delivery.RoutingKey == SubmissionReceivedRoutingKey ? received : graded;
        seen.Add(id);
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {delivery.RoutingKey} {body}");
        Console.WriteLine($"{StudentInfo.Tag} Thong ke: da nhan {received.Count} bai, da cham {graded.Count} bai");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        await channel.BasicNackAsync(delivery.DeliveryTag, false, false);
        return;
    }
    await channel.BasicAckAsync(delivery.DeliveryTag, false);
};
await channel.BasicConsumeAsync(AnalyticsQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe submission.received + submission.graded");
await Task.Delay(Timeout.Infinite);
