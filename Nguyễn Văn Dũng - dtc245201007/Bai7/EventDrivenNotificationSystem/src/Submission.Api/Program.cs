using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var rabbitHost = Environment.GetEnvironmentVariable("RabbitMQ_HostName") ?? "localhost";

app.MapGet("/", () => $"{StudentInfo.Tag} Submission.Api dang chay tren cong 5200.");

app.MapPost("/api/submissions", async (SubmissionRequest req) =>
{
    var submissionId = $"SUB-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";
    var eventId = $"EVT-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";
    var fileName = string.IsNullOrWhiteSpace(req.FileName) ? "baitap.zip" : req.FileName;

    var evt = new SubmissionSubmittedEvent(
        EventId: eventId,
        SubmissionId: submissionId,
        StudentId: string.IsNullOrWhiteSpace(req.StudentId) ? StudentInfo.Mssv : req.StudentId,
        AssignmentId: string.IsNullOrWhiteSpace(req.AssignmentId) ? "LAB07" : req.AssignmentId,
        FileName: fileName,
        SubmittedAt: DateTimeOffset.UtcNow);

    var factory = new ConnectionFactory
    {
        HostName = rabbitHost,
        ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
    };

    await using var connection = await factory.CreateConnectionAsync();
    await using var channel = await connection.CreateChannelAsync();

    await channel.ExchangeDeclareAsync(
        exchange: EduSubmitTopology.Exchange,
        type: ExchangeType.Topic,
        durable: true,
        autoDelete: false,
        arguments: null);

    var json = JsonSerializer.Serialize(evt);
    var body = Encoding.UTF8.GetBytes(json);

    var props = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = evt.EventId,
        Type = EduSubmitTopology.SubmissionSubmitted,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: EduSubmitTopology.Exchange,
        routingKey: EduSubmitTopology.SubmissionSubmitted,
        mandatory: false,
        basicProperties: props,
        body: body);

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da phat {evt.EventId} ({evt.SubmissionId}) -> {EduSubmitTopology.SubmissionSubmitted}");

    return Results.Accepted($"/api/submissions/{submissionId}", new
    {
        Message = $"{StudentInfo.Tag} Da tiep nhan bai nop va phat su kien.",
        Event = evt
    });
});

app.Run();