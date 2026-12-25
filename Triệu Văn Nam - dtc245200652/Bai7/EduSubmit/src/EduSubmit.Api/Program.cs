using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR();
builder.Services.AddHostedService<SubmissionEventsBridge>();

var app = builder.Build();
var submissions = new ConcurrentDictionary<string, SubmissionRecord>(StringComparer.OrdinalIgnoreCase);

app.MapGet("/", () => $"{StudentInfo.Tag} EduSubmit.Api running");

app.MapPost("/api/submissions", (SubmissionCreateRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.SubmissionId) ||
        string.IsNullOrWhiteSpace(req.StudentCode) ||
        string.IsNullOrWhiteSpace(req.ProblemCode))
    {
        return Results.BadRequest(new
        {
            tag = StudentInfo.Tag,
            error = "submissionId, studentCode, and problemCode are required."
        });
    }

    var record = new SubmissionRecord(
        req.SubmissionId.Trim(),
        req.StudentCode.Trim(),
        req.ProblemCode.Trim(),
        string.IsNullOrWhiteSpace(req.Language) ? "csharp" : req.Language.Trim(),
        "Accepted",
        DateTimeOffset.UtcNow);

    if (!submissions.TryAdd(record.SubmissionId, record))
    {
        var existing = submissions[record.SubmissionId];
        return Results.Accepted($"/api/submissions/{existing.SubmissionId}", new
        {
            tag = StudentInfo.Tag,
            duplicate = true,
            data = existing
        });
    }

    return Results.Accepted($"/api/submissions/{record.SubmissionId}", new
    {
        tag = StudentInfo.Tag,
        duplicate = false,
        data = record
    });
});

app.MapGet("/api/submissions/{id}", (string id) =>
{
    if (!submissions.TryGetValue(id, out var record))
    {
        return Results.NotFound(new
        {
            tag = StudentInfo.Tag,
            error = $"Submission '{id}' not found."
        });
    }

    return Results.Ok(new
    {
        tag = StudentInfo.Tag,
        data = record
    });
});

app.MapHub<SubmissionsHub>("/hubs/submissions");
app.Run();

public sealed record SubmissionCreateRequest(
    string? SubmissionId,
    string? StudentCode,
    string? ProblemCode,
    string? Language);

public sealed record SubmissionRecord(
    string SubmissionId,
    string StudentCode,
    string ProblemCode,
    string Language,
    string Status,
    DateTimeOffset CreatedAtUtc);

public sealed class SubmissionsHub : Hub
{
    public Task JoinSubmission(string submissionId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, $"sub:{submissionId}");
}

public sealed class SubmissionEventsBridge(
    IHubContext<SubmissionsHub> hubContext,
    ILogger<SubmissionEventsBridge> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<string, byte> _processedIds = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost"
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        const string apiQueue = "edusubmit.api.signalr.queue";
        await channel.ExchangeDeclareAsync(MessagingNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(apiQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(apiQueue, MessagingNames.Exchange, MessagingNames.SubmissionGraded, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 10, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, args) =>
        {
            var json = Encoding.UTF8.GetString(args.Body.ToArray());
            var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
            var eventId = args.BasicProperties?.MessageId ?? evt?.EventId ?? Guid.NewGuid().ToString("N");

            if (!_processedIds.TryAdd(eventId, 1))
            {
                await channel.BasicAckAsync(args.DeliveryTag, multiple: false, stoppingToken);
                return;
            }

            if (evt is not null)
            {
                await hubContext.Clients.Group($"sub:{evt.SubmissionId}")
                    .SendAsync("SubmissionGraded", evt, stoppingToken);
                await hubContext.Clients.All
                    .SendAsync("SubmissionGraded", evt, stoppingToken);
                logger.LogInformation("{Tag} Push SignalR {EventId} ({SubId})", StudentInfo.Tag, eventId, evt.SubmissionId);
            }

            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, stoppingToken);
        };

        await channel.BasicConsumeAsync(apiQueue, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
