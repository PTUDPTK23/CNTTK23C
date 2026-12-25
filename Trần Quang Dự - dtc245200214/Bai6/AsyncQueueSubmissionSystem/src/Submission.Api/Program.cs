using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory
    {
        HostName = builder.Configuration["RabbitMQ:HostName"] ?? "localhost",
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };
    return factory.CreateConnectionAsync().GetAwaiter().GetResult();
});

var app = builder.Build();

app.MapPost("/api/submissions", async (SubmitRequest request, IConnection connection) =>
{
    var submissionId = $"SUB-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    var job = new SubmissionJob(
        SubmissionId: submissionId,
        StudentId: request.StudentId,
        AssignmentId: request.AssignmentId,
        Content: request.Content,
        SubmittedAt: DateTimeOffset.UtcNow);

    await using var channel = await connection.CreateChannelAsync();
    await channel.QueueDeclareAsync(
        queue: QueueNames.SubmissionQueue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
    var props = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = job.SubmissionId,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.SubmissionQueue,
        mandatory: false,
        basicProperties: props,
        body: body);

    return Results.Accepted($"/api/submissions/{submissionId}", new
    {
        job.SubmissionId,
        Status = "Queued",
        Queue = QueueNames.SubmissionQueue,
        job.SubmittedAt
    });
});

app.Run();

public sealed record SubmitRequest(string StudentId, string AssignmentId, string Content);