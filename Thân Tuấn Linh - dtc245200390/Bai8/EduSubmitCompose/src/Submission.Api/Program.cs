// ===== Bài 8 – PI 8.3: Submission.Api trong Docker Compose =====
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);

var rabbitHost = builder.Configuration["RabbitMq:HostName"] ?? "localhost";
builder.Services.AddSingleton(new RabbitMqPublisher(rabbitHost));
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();

app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"
app.Logger.LogInformation("{Tag} Submission.Api khoi dong. RabbitMQ={Host}, May={Machine}",
    StudentInfo.Tag, rabbitHost, Environment.MachineName);

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

var store = new SubmissionStore();
var nextId = StudentInfo.IdBase;

app.MapPost("/api/submissions", async (SubmissionRequest req, RabbitMqPublisher publisher, ILogger<Program> log) =>
{
    if (req.AssignmentId <= 0 || string.IsNullOrWhiteSpace(req.StudentId) || string.IsNullOrWhiteSpace(req.AnswerText))
        return Results.BadRequest(new { error = "assignmentId, studentId, answerText la bat buoc" });

    var id = Interlocked.Increment(ref nextId);
    store.Save(new SubmissionStatus(id, "Processing"));
    var job = new GradingJob(id, req.AssignmentId, req.StudentId, req.AnswerText);
    try
    {
        await publisher.PublishAsync(RabbitTopology.SubmissionCreatedKey, job);
        log.LogInformation("{Tag} Da nhan bai nop {Id} cua {Student}, day vao hang doi {Queue}",
            StudentInfo.Tag, id, req.StudentId, RabbitTopology.GradingQueue);
        return Results.Accepted($"/api/submissions/{id}", new SubmissionStatus(id, "Processing"));
    }
    catch (Exception ex)
    {
        log.LogError("{Tag} Khong gui duoc job {Id} toi RabbitMQ: {Error}", StudentInfo.Tag, id, ex.Message);
        return Results.Problem(title: "Khong gui duoc job", detail: $"RabbitMQ ({rabbitHost}) khong san sang: {ex.GetType().Name}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/submissions/{id:int}", (int id) =>
{
    var s = store.Find(id);
    return s is null ? Results.NotFound(new { error = $"Khong tim thay bai nop {id}" }) : Results.Ok(s);
});

app.Run();
return 0;

// ---- Lưu trạng thái bài nộp trong bộ nhớ ----
public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, SubmissionStatus> _items = new();
    public void Save(SubmissionStatus s) => _items[s.SubmissionId] = s;
    public SubmissionStatus? Find(int id) => _items.TryGetValue(id, out var s) ? s : null;
}

// ---- Gửi tin nhắn lên RabbitMQ ----
public sealed class RabbitMqPublisher(string hostName)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IChannel? _channel;

    private async Task<IChannel> GetChannelAsync()
    {
        if (_channel is { IsOpen: true }) return _channel;
        await _gate.WaitAsync();
        try
        {
            if (_channel is { IsOpen: true }) return _channel;
            var factory = new ConnectionFactory
            {
                HostName = hostName,
                ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
            };
            var conn = await factory.CreateConnectionAsync();
            var ch = await conn.CreateChannelAsync();
            await ch.ExchangeDeclareAsync(RabbitTopology.Exchange, ExchangeType.Topic, durable: true);
            await ch.QueueDeclareAsync(RabbitTopology.GradingQueue, durable: true, exclusive: false, autoDelete: false);
            await ch.QueueBindAsync(RabbitTopology.GradingQueue, RabbitTopology.Exchange, RabbitTopology.SubmissionCreatedKey);
            await ch.QueueDeclareAsync(RabbitTopology.NotificationQueue, durable: true, exclusive: false, autoDelete: false);
            await ch.QueueBindAsync(RabbitTopology.NotificationQueue, RabbitTopology.Exchange, RabbitTopology.SubmissionGradedKey);
            _channel = ch;
            return ch;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task PublishAsync<T>(string routingKey, T message)
    {
        var ch = await GetChannelAsync();
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, JsonOptions));
        var props = new BasicProperties { DeliveryMode = DeliveryModes.Persistent, ContentType = "application/json" };
        await ch.BasicPublishAsync(RabbitTopology.Exchange, routingKey, mandatory: true, basicProperties: props, body: body);
    }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
