using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

var rabbitHost = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory { HostName = rabbitHost };
    return factory.CreateConnectionAsync("EduSubmit-Api").GetAwaiter().GetResult();
});

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit.Api",
    queue = EduSubmitQueues.GradingQueue,
    status = "running"
}));

app.MapPost("/api/submissions", async (
    CreateSubmissionRequest request,
    SubmissionStore store,
    IConnection connection,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentCode) ||
        string.IsNullOrWhiteSpace(request.AssignmentCode) ||
        string.IsNullOrWhiteSpace(request.SourceCode))
    {
        return Results.BadRequest(new { message = "Thieu studentCode, assignmentCode hoac sourceCode." });
    }

    var submissionId = $"SUB-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    var now = DateTimeOffset.UtcNow;

    var message = new SubmissionMessage(
        submissionId,
        request.StudentCode.Trim(),
        request.AssignmentCode.Trim(),
        request.SourceCode,
        now);

    var record = store.UpsertQueued(message);

    await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
    await channel.QueueDeclareAsync(
        queue: EduSubmitQueues.GradingQueue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null,
        cancellationToken: ct);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
    var props = new BasicProperties
    {
        Persistent = true,
        ContentType = "application/json"
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: EduSubmitQueues.GradingQueue,
        mandatory: false,
        basicProperties: props,
        body: body,
        cancellationToken: ct);

    return Results.Accepted($"/api/submissions/{submissionId}", record);
});

app.MapGet("/api/submissions/{submissionId}", (string submissionId, SubmissionStore store) =>
{
    var record = store.Get(submissionId);
    return record is null ? Results.NotFound() : Results.Ok(record);
});

app.MapGet("/api/submissions", (SubmissionStore store) => Results.Ok(store.GetAll()));

app.Run("http://localhost:5080");