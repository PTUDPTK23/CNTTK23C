using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using static EduSubmit.Contracts.MessagingNames;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
var app = builder.Build();
app.MapHealthChecks("/health");
var submissions = new ConcurrentDictionary<int, SubmissionStatusResponse>();
int next = StudentInfo.SubmissionIdBase;
var factory = new ConnectionFactory
{
    HostName = builder.Configuration["RabbitMq:HostName"] ?? "localhost",
    ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
};

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/submissions/{id:int}", (int id) =>
    submissions.TryGetValue(id, out var item) ? Results.Ok(item) : Results.NotFound());

app.MapPost("/api/submissions", async (SubmitAssignmentRequest request) =>
{
    if (request.AssignmentId <= 0 || string.IsNullOrWhiteSpace(request.StudentId)
        || string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest();

    int id = Interlocked.Increment(ref next);
    var job = new GradingJobMessage(id, request.AssignmentId, request.StudentId,
        request.AnswerText, DateTimeOffset.UtcNow);
    await using var connection = await factory.CreateConnectionAsync();
    await using var channel = await connection.CreateChannelAsync(
        new CreateChannelOptions(true, true));
    await channel.QueueDeclareAsync(GradingQueue, true, false, false);
    var props = new BasicProperties
    {
        Persistent = true, ContentType = "application/json", MessageId = id.ToString()
    };
    await channel.BasicPublishAsync("", GradingQueue, true, props, JsonSerializer.SerializeToUtf8Bytes(job));
    await channel.ExchangeDeclareAsync(SubmissionEventsExchange, ExchangeType.Topic, true, false);
    var received = new SubmissionReceivedEvent(id, job.AssignmentId, job.StudentId, job.SubmittedAt);
    props.Type = nameof(SubmissionReceivedEvent);
    await channel.BasicPublishAsync(SubmissionEventsExchange, SubmissionReceivedRoutingKey,
        false, props, JsonSerializer.SerializeToUtf8Bytes(received));
    submissions[id] = new(id, "Processing");
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Nhan bai {id}, da day job vao hang doi.");
    string url = $"/api/submissions/{id}";
    return Results.Accepted(url, new SubmissionAcceptedResponse(id, "Processing", url));
});
app.Run();
return 0;
