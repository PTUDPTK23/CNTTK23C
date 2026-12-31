using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ_HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = hostName,
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(BrokerNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
await channel.QueueDeclareAsync(BrokerNames.GradingQueue, durable: true, exclusive: false, autoDelete: false);
await channel.QueueBindAsync(BrokerNames.GradingQueue, BrokerNames.Exchange, RoutingKeys.SubmissionCreated);

Console.WriteLine($"{StudentInfo.Tag} [Grading.Worker] Dang cho bai nop tu {BrokerNames.GradingQueue}...");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    var created = JsonSerializer.Deserialize<SubmissionCreatedEvent>(json);
    if (created is null)
    {
        await channel.BasicNackAsync(ea.DeliveryTag, false, false);
        return;
    }

    Console.WriteLine($"{StudentInfo.Tag} [Grading.Worker] Dang cham bai #{created.SubmissionId} ({created.AssignmentName})...");
    await Task.Delay(TimeSpan.FromSeconds(2));

    var score = Math.Round(7.0 + Random.Shared.NextDouble() * 3.0, 2);
    var gradedEventId = $"GRD-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";
    var graded = new SubmissionGradedEvent(
        EventId: gradedEventId,
        SubmissionId: created.SubmissionId,
        StudentId: created.StudentId,
        Score: score,
        Status: "Graded",
        GradedAt: DateTimeOffset.UtcNow);

    var outBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(graded));
    var props = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = gradedEventId,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: BrokerNames.Exchange,
        routingKey: RoutingKeys.SubmissionGraded,
        mandatory: false,
        basicProperties: props,
        body: outBody);

    await channel.BasicAckAsync(ea.DeliveryTag, false);
    Console.WriteLine($"{StudentInfo.Tag} [Grading.Worker] Cham xong bai #{created.SubmissionId}: {score} diem -> da phat {gradedEventId}");
};

await channel.BasicConsumeAsync(BrokerNames.GradingQueue, autoAck: false, consumer: consumer);
await Task.Delay(Timeout.InfiniteTimeSpan);