using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var hostName = Environment.GetEnvironmentVariable("RabbitMQ_HostName") ?? "localhost";

app.MapPost("/submissions", async (SubmissionRequest request) =>
{
    var factory = new ConnectionFactory
    {
        HostName = hostName,
        ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
    };

    await using var connection = await factory.CreateConnectionAsync();
    await using var channel = await connection.CreateChannelAsync();

    await channel.ExchangeDeclareAsync(
        exchange: BrokerNames.Exchange,
        type: ExchangeType.Topic,
        durable: true,
        autoDelete: false,
        arguments: null);

    var eventId = $"SUB-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";
    var evt = new SubmissionCreatedEvent(
        EventId: eventId,
        SubmissionId: request.SubmissionId,
        StudentId: request.StudentId,
        AssignmentName: request.AssignmentName,
        CreatedAt: DateTimeOffset.UtcNow);

    var json = JsonSerializer.Serialize(evt);
    var body = Encoding.UTF8.GetBytes(json);
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = eventId,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: BrokerNames.Exchange,
        routingKey: RoutingKeys.SubmissionCreated,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine($"{StudentInfo.Tag} [Submission.Api] Da phat {eventId} cho bai nop #{request.SubmissionId}");
    return Results.Accepted($"/submissions/{request.SubmissionId}", new { evt.EventId, evt.SubmissionId, Status = "Queued" });
});

app.Run("http://localhost:5001");

public sealed record SubmissionRequest(int SubmissionId, string StudentId, string AssignmentName);