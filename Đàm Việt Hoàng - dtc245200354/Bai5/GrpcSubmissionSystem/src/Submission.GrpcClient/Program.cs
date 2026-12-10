using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
var restUrl = args.Length > 1 ? args[1] : "http://localhost:5102";

var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

// 1. Goi gRPC truc tiep (Step 7)
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);

Console.WriteLine("=== (1) KET QUA GOI gRPC TRUC TIEP ===");
Console.WriteLine($"SubmissionId: {reply.SubmissionId}");
Console.WriteLine($"Score: {reply.Score}");
Console.WriteLine($"Feedback: {reply.Feedback}");
Console.WriteLine($"Grader: {reply.Grader}");

// 2. So sanh kich thuoc noi dung JSON va Protobuf (Step 7 - Trang 58)
var reqPb = req.CalculateSize() + 5;
var reqJson = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));

var repPb = reply.CalculateSize() + 5;
var repJson = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine("\n=== (2) SO KICH THUOC NOI DUNG GOI TIN ===");
Console.WriteLine($"Yeu cau  : JSON {reqJson,3} B | Protobuf {reqPb,3} B");
Console.WriteLine($"Phan hoi : JSON {repJson,3} B | Protobuf {repPb,3} B");
Console.WriteLine($"Tong     : JSON {reqJson + repJson,3} B | Protobuf {reqPb + repPb,3} B ({(reqPb + repPb) * 100.0 / (reqJson + repJson):F1}%)");

Console.WriteLine("\nProtobuf (hex):");
Console.WriteLine(Convert.ToHexString(req.ToByteArray()));

// 3. BT2: WatchSubmissions (server streaming)
Console.WriteLine("\n=== (3) BT2 - WatchSubmissions(SV001) ===");
using (var watchCts = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
{
    using var watchCall = grading.WatchSubmissions(
        new WatchRequest { StudentId = "SV001" },
        cancellationToken: watchCts.Token);

    var watchTask = Task.Run(async () =>
    {
        try
        {
            await foreach (var r in watchCall.ResponseStream.ReadAllAsync(watchCts.Token))
            {
                Console.WriteLine($"[luong] bai {r.SubmissionId} cua {r.StudentId}: {r.Score} diem luc {r.GradedAt}");
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
        {
            Console.WriteLine("=> Da huy luong WatchSubmissions.");
        }
    });

    await Task.Delay(150);
    await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1002,
        AssignmentId = 1,
        StudentId = "SV002",
        AnswerText = "Bai nop cua SV002 khong duoc day vao luong SV001."
    });
    await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1003,
        AssignmentId = 1,
        StudentId = "SV001",
        AnswerText = "gRPC su dung HTTP/2 va Protocol Buffers de toi uu giao tiep giua cac dich vu noi bo."
    });

    await watchTask;
}

// 4. BT1: GetSubmissionHistory
Console.WriteLine("\n=== (4) BT1 - GetSubmissionHistory ===");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"Lich su cua {history.StudentId}: {history.Records.Count} bai");
foreach (var rec in history.Records)
{
    Console.WriteLine($" - Bai {rec.SubmissionId}: {rec.Score} diem ({rec.GradedAt})");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}

// 5. BT3: So sanh 100 lan goi REST vs gRPC (dem byte that tren socket)
Console.WriteLine("\n=== (5) BT3 - So sanh 100 lan goi REST vs gRPC ===");
await RunBenchmarkAsync(gradingUrl, restUrl, answer);

static async Task RunBenchmarkAsync(string grpcUrl, string restBaseUrl, string answerText)
{
    var grpcCounter = new ByteCounter();
    var grpcHandler = CreateCountingHandler(grpcCounter);
    using var grpcChannel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpHandler = grpcHandler
    });
    var grpcClient = new GradingService.GradingServiceClient(grpcChannel);

    // Warmup
    await grpcClient.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = answerText
    });
    grpcCounter.Reset();

    var swGrpc = Stopwatch.StartNew();
    for (var i = 0; i < 100; i++)
    {
        await grpcClient.GradeSubmissionAsync(new GradeSubmissionRequest
        {
            SubmissionId = 1000 + i,
            AssignmentId = 1,
            StudentId = "BENCH",
            AnswerText = answerText
        });
    }
    swGrpc.Stop();

    var restCounter = new ByteCounter();
    using var restHandler = CreateCountingHandler(restCounter);
    using var httpClient = new HttpClient(restHandler);

    var useHttp2Fallback = false;
    var restEndpoint = $"{restBaseUrl.TrimEnd('/')}/api/grading";
    try
    {
        using var ping = await httpClient.PostAsJsonAsync(restEndpoint, new
        {
            submissionId = 1,
            assignmentId = 1,
            studentId = "BENCH",
            answerText
        });
        ping.EnsureSuccessStatusCode();
    }
    catch
    {
        // Fallback sang cong gRPC voi HTTP/2 neu dich vu chi chay --urls http://localhost:5101
        useHttp2Fallback = true;
        restEndpoint = $"{grpcUrl.TrimEnd('/')}/api/grading";
        httpClient.DefaultRequestVersion = HttpVersion.Version20;
        httpClient.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact;
        using var ping = await httpClient.PostAsJsonAsync(restEndpoint, new
        {
            submissionId = 1,
            assignmentId = 1,
            studentId = "BENCH",
            answerText
        });
        ping.EnsureSuccessStatusCode();
    }

    restCounter.Reset();
    var swRest = Stopwatch.StartNew();
    for (var i = 0; i < 100; i++)
    {
        using var resp = await httpClient.PostAsJsonAsync(restEndpoint, new
        {
            submissionId = 1000 + i,
            assignmentId = 1,
            studentId = "BENCH",
            answerText
        });
        resp.EnsureSuccessStatusCode();
        _ = await resp.Content.ReadAsStringAsync();
    }
    swRest.Stop();

    var restTotal = restCounter.Sent + restCounter.Received;
    var grpcTotal = grpcCounter.Sent + grpcCounter.Received;
    var protoTag = useHttp2Fallback ? "HTTP/2" : "HTTP/1.1";

    Console.WriteLine($"REST ({restEndpoint}, {protoTag}): gui {restCounter.Sent} B, nhan {restCounter.Received} B, tong {restTotal} B, thoi gian {swRest.ElapsedMilliseconds} ms");
    Console.WriteLine($"gRPC ({grpcUrl}, HTTP/2)  : gui {grpcCounter.Sent} B, nhan {grpcCounter.Received} B, tong {grpcTotal} B, thoi gian {swGrpc.ElapsedMilliseconds} ms");
    if (restTotal > 0)
    {
        Console.WriteLine($"gRPC / REST (byte): {grpcTotal * 100.0 / restTotal:F1}%");
    }
}

static SocketsHttpHandler CreateCountingHandler(ByteCounter counter)
{
    return new SocketsHttpHandler
    {
        ConnectCallback = async (context, cancellationToken) =>
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
            var networkStream = new NetworkStream(socket, ownsSocket: true);
            return new CountingStream(networkStream, counter);
        }
    };
}

sealed class ByteCounter
{
    private long _sent;
    private long _received;

    public long Sent => Interlocked.Read(ref _sent);
    public long Received => Interlocked.Read(ref _received);

    public void AddSent(int count) => Interlocked.Add(ref _sent, count);
    public void AddReceived(int count) => Interlocked.Add(ref _received, count);
    public void Reset()
    {
        Interlocked.Exchange(ref _sent, 0);
        Interlocked.Exchange(ref _received, 0);
    }
}

sealed class CountingStream(Stream inner, ByteCounter counter) : Stream
{
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length;
    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken ct) => inner.FlushAsync(ct);

    public override int Read(byte[] buffer, int offset, int count)
    {
        var n = inner.Read(buffer, offset, count);
        if (n > 0) counter.AddReceived(n);
        return n;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        var n = await inner.ReadAsync(buffer, ct);
        if (n > 0) counter.AddReceived(n);
        return n;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        counter.AddSent(count);
        inner.Write(buffer, offset, count);
    }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
    {
        counter.AddSent(buffer.Length);
        return inner.WriteAsync(buffer, ct);
    }

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}
