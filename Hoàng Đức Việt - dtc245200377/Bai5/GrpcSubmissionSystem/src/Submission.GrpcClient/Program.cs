using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = GetArgValue(args, "--grading") ?? "http://localhost:5101";
var restBenchUrl = GetArgValue(args, "--rest-bench") ?? "http://localhost:5102";
var apiUrl = GetArgValue(args, "--api") ?? "http://localhost:5000";
var mode = (GetArgValue(args, "--mode") ?? "all").ToLowerInvariant();

if (mode is "all" or "step7")
{
    await RunStep7DirectAndSizeAsync(gradingUrl);
}

if (mode is "all" or "bt1")
{
    await RunBt1HistoryAsync(gradingUrl);
}

if (mode is "all" or "bt2")
{
    await RunBt2WatchStreamAsync(gradingUrl, apiUrl);
}

if (mode is "all" or "bt3")
{
    await RunBt3BenchmarkAsync(gradingUrl, restBenchUrl);
}

return;

static string? GetArgValue(string[] args, string flag)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
        {
            return args[i + 1];
        }
    }

    return null;
}

static async Task RunStep7DirectAndSizeAsync(string gradingUrl)
{
    Console.WriteLine("=== BUOC 7: GOI gRPC TRUC TIEP & DO JSON vs PROTOBUF ===");
    using var channel = GrpcChannel.ForAddress(gradingUrl);
    var client = new GradingService.GradingServiceClient(channel);

    const string sampleAnswer = "gRPC dung hop dong .proto de tao client stub va server stub.";
    var req = new GradeSubmissionRequest
    {
        SubmissionId = 1001,
        AssignmentId = 1,
        StudentId = "SV001",
        AnswerText = sampleAnswer
    };

    var reply = await client.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Ket qua gRPC: submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");
    Console.WriteLine($"Feedback: {reply.Feedback}");

    var reqProtoBytes = req.ToByteArray();
    var replyProtoBytes = reply.ToByteArray();
    var reqPbWithFrame = reqProtoBytes.Length + 5;
    var replyPbWithFrame = replyProtoBytes.Length + 5;

    var reqJson = JsonSerializer.Serialize(new
    {
        submissionId = req.SubmissionId,
        assignmentId = req.AssignmentId,
        studentId = req.StudentId,
        answerText = req.AnswerText
    });
    var replyJson = JsonSerializer.Serialize(new
    {
        submissionId = reply.SubmissionId,
        score = reply.Score,
        feedback = reply.Feedback,
        grader = reply.Grader
    });

    var reqJsonBytes = Encoding.UTF8.GetByteCount(reqJson);
    var replyJsonBytes = Encoding.UTF8.GetByteCount(replyJson);
    var totalJson = reqJsonBytes + replyJsonBytes;
    var totalPb = reqPbWithFrame + replyPbWithFrame;

    Console.WriteLine();
    Console.WriteLine("So kich thuoc noi dung goi tin (1 yeu cau + 1 phan hoi):");
    Console.WriteLine($"  Yeu cau : JSON {reqJsonBytes} B | Protobuf {reqPbWithFrame} B ({reqProtoBytes.Length} payload + 5 khung gRPC) -> {reqPbWithFrame * 100.0 / reqJsonBytes:F1}%");
    Console.WriteLine($"  Phan hoi: JSON {replyJsonBytes} B | Protobuf {replyPbWithFrame} B ({replyProtoBytes.Length} payload + 5 khung gRPC) -> {replyPbWithFrame * 100.0 / replyJsonBytes:F1}%");
    Console.WriteLine($"  Tong    : JSON {totalJson} B | Protobuf {totalPb} B -> {totalPb * 100.0 / totalJson:F1}%");
    Console.WriteLine($"Protobuf request hex (24 byte dau): {Convert.ToHexString(reqProtoBytes.AsSpan(0, Math.Min(24, reqProtoBytes.Length)))}...");
    Console.WriteLine();
}

static async Task RunBt1HistoryAsync(string gradingUrl)
{
    Console.WriteLine("=== BT1: GetSubmissionHistory (UNARY TRA REPEATED) ===");
    using var channel = GrpcChannel.ForAddress(gradingUrl);
    var client = new GradingService.GradingServiceClient(channel);

    // Dam bao SV001 co them mot bai diem 10 de thay du lich su nhieu bai
    await client.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1002,
        AssignmentId = 1,
        StudentId = "SV001",
        AnswerText = "Dich vu gRPC su dung HTTP/2 multiplexing va Protocol Buffers nhi phan de giao tiep giua cac microservice."
    }, deadline: DateTime.UtcNow.AddSeconds(3));

    var history = await client.GetSubmissionHistoryAsync(
        new HistoryRequest { StudentId = "SV001" },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"BT1 - GetSubmissionHistory({history.StudentId}): {history.Records.Count} ban ghi");
    foreach (var rec in history.Records)
    {
        Console.WriteLine($"  - bai {rec.SubmissionId} | assignment {rec.AssignmentId} | {rec.Score} diem | luc {rec.GradedAt}");
    }

    try
    {
        await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
    {
        Console.WriteLine($"BT1 - student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
    }

    Console.WriteLine();
}

static async Task RunBt2WatchStreamAsync(string gradingUrl, string apiUrl)
{
    Console.WriteLine("=== BT2: WatchSubmissions (SERVER STREAMING THEO student_id) ===");
    using var channel = GrpcChannel.ForAddress(gradingUrl);
    var grpcClient = new GradingService.GradingServiceClient(channel);
    using var http = new HttpClient { BaseAddress = new Uri(apiUrl) };

    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var receivedEvents = new List<GradeRecord>();

    using var watchCall = grpcClient.WatchSubmissions(
        new WatchRequest { StudentId = "SV001" },
        cancellationToken: cts.Token);

    var readTask = Task.Run(async () =>
    {
        try
        {
            await foreach (var rec in watchCall.ResponseStream.ReadAllAsync(cts.Token))
            {
                receivedEvents.Add(rec);
                Console.WriteLine($"  [luong SV001] bai {rec.SubmissionId} cua {rec.StudentId}: {rec.Score} diem luc {rec.GradedAt}");
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
        {
        }
        catch (OperationCanceledException)
        {
        }
    });

    await Task.Delay(300);

    await PostViaRestAsync(http, 1, "SV001", "gRPC dung hop dong .proto");
    await PostViaRestAsync(http, 1, "SV002", "gRPC dung hop dong .proto de tao client stub va server stub.");
    await PostViaRestAsync(http, 1, "SV001", "gRPC su dung HTTP/2, Protocol Buffers nhi phan va ho tro streaming rat hieu qua trong he thong phan tan.");

    await Task.Delay(500);
    cts.Cancel();
    await readTask;

    Console.WriteLine($"=> Luong WatchSubmissions(SV001) nhan {receivedEvents.Count} su kien (da loc bo bai cua SV002), da huy luong an toan.");
    Console.WriteLine();
}

static async Task PostViaRestAsync(HttpClient http, int assignmentId, string studentId, string answerText)
{
    using var resp = await http.PostAsJsonAsync("/api/submissions", new
    {
        assignmentId,
        studentId,
        answerText
    });
    var body = await resp.Content.ReadAsStringAsync();
    Console.WriteLine($"  REST POST /api/submissions ({studentId}) -> {(int)resp.StatusCode} {body}");
}

static async Task RunBt3BenchmarkAsync(string gradingUrl, string restBenchUrl)
{
    Console.WriteLine("=== BT3: SO SANH 100 LAN GOI REST vs gRPC (DEM BYTE SOCKET THAT) ===");
    const int calls = 100;
    const int runs = 3;
    const string benchAnswer = "gRPC dung hop dong .proto de tao client stub va server stub.";

    var reqPayload = new
    {
        submissionId = 9001,
        assignmentId = 1,
        studentId = "BENCH",
        answerText = benchAnswer
    };
    var grpcReq = new GradeSubmissionRequest
    {
        SubmissionId = 9001,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = benchAnswer
    };

    var jsonBodyBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(reqPayload));
    var pbBodyBytes = grpcReq.CalculateSize() + 5;
    Console.WriteLine($"Noi dung 1 yeu cau: JSON {jsonBodyBytes} byte | Protobuf {pbBodyBytes} byte");
    Console.WriteLine();

    for (var run = 1; run <= runs; run++)
    {
        var restStats = await MeasureRest100Async(restBenchUrl, reqPayload, calls);
        var grpcStats = await MeasureGrpc100Async(gradingUrl, grpcReq, calls);
        var ratio = grpcStats.TotalBytes * 100.0 / restStats.TotalBytes;

        Console.WriteLine($"Lan {run}:");
        Console.WriteLine($"  REST :5102 gui {restStats.SentBytes,6} B, nhan {restStats.ReceivedBytes,6} B, tong {restStats.TotalBytes,6} B | {restStats.ElapsedMs,6:F1} ms");
        Console.WriteLine($"  gRPC :5101 gui {grpcStats.SentBytes,6} B, nhan {grpcStats.ReceivedBytes,6} B, tong {grpcStats.TotalBytes,6} B | {grpcStats.ElapsedMs,6:F1} ms");
        Console.WriteLine($"  gRPC / REST (byte): {ratio:F1}%");
    }

    Console.WriteLine();
}

static async Task<BenchStats> MeasureRest100Async(string restBenchUrl, object payload, int calls)
{
    var counter = new SocketByteCounter();
    using var handler = CreateCountingHandler(counter);
    using var http = new HttpClient(handler) { BaseAddress = new Uri(restBenchUrl) };

    // 1 lan warm-up de mo ket noi TCP
    using (var warm = await http.PostAsJsonAsync("/api/grading", payload))
    {
        warm.EnsureSuccessStatusCode();
        _ = await warm.Content.ReadAsByteArrayAsync();
    }

    counter.Reset();
    var sw = Stopwatch.StartNew();
    for (var i = 0; i < calls; i++)
    {
        using var resp = await http.PostAsJsonAsync("/api/grading", payload);
        resp.EnsureSuccessStatusCode();
        _ = await resp.Content.ReadAsByteArrayAsync();
    }
    sw.Stop();

    return new BenchStats(counter.SentBytes, counter.ReceivedBytes, sw.Elapsed.TotalMilliseconds);
}

static async Task<BenchStats> MeasureGrpc100Async(string gradingUrl, GradeSubmissionRequest req, int calls)
{
    var counter = new SocketByteCounter();
    using var handler = CreateCountingHandler(counter);
    using var channel = GrpcChannel.ForAddress(gradingUrl, new GrpcChannelOptions { HttpHandler = handler });
    var client = new GradingService.GradingServiceClient(channel);

    // 1 lan warm-up de hoan tat HTTP/2 preface va HPACK
    _ = await client.GradeSubmissionAsync(req);

    counter.Reset();
    var sw = Stopwatch.StartNew();
    for (var i = 0; i < calls; i++)
    {
        _ = await client.GradeSubmissionAsync(req);
    }
    sw.Stop();

    return new BenchStats(counter.SentBytes, counter.ReceivedBytes, sw.Elapsed.TotalMilliseconds);
}

static SocketsHttpHandler CreateCountingHandler(SocketByteCounter counter) => new()
{
    ConnectCallback = async (context, cancellationToken) =>
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
            var networkStream = new NetworkStream(socket, ownsSocket: true);
            return new CountingStream(networkStream, counter);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
};

internal readonly record struct BenchStats(long SentBytes, long ReceivedBytes, double ElapsedMs)
{
    public long TotalBytes => SentBytes + ReceivedBytes;
}

internal sealed class SocketByteCounter
{
    private long _sent;
    private long _received;

    public long SentBytes => Interlocked.Read(ref _sent);
    public long ReceivedBytes => Interlocked.Read(ref _received);

    public void AddSent(int count) => Interlocked.Add(ref _sent, count);
    public void AddReceived(int count) => Interlocked.Add(ref _received, count);

    public void Reset()
    {
        Interlocked.Exchange(ref _sent, 0);
        Interlocked.Exchange(ref _received, 0);
    }
}

internal sealed class CountingStream(Stream inner, SocketByteCounter counter) : Stream
{
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length;
    public override long Position { get => inner.Position; set => inner.Position = value; }

    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = inner.Read(buffer, offset, count);
        if (read > 0) counter.AddReceived(read);
        return read;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var read = await inner.ReadAsync(buffer, offset, count, cancellationToken);
        if (read > 0) counter.AddReceived(read);
        return read;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken);
        if (read > 0) counter.AddReceived(read);
        return read;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        if (count > 0) counter.AddSent(count);
        inner.Write(buffer, offset, count);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        if (count > 0) counter.AddSent(count);
        return inner.WriteAsync(buffer, offset, count, cancellationToken);
    }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (buffer.Length > 0) counter.AddSent(buffer.Length);
        return inner.WriteAsync(buffer, cancellationToken);
    }

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }

    public override ValueTask DisposeAsync() => inner.DisposeAsync();
}
