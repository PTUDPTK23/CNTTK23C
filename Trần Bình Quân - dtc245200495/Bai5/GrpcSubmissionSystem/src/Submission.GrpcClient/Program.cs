using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
var restApiUrl = args.Length > 1 ? args[1] : "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

// (1) Goi gRPC truc tiep: GradeSubmission
var sampleAnswer = "gRPC dung hop dong .proto de tao client stub va server stub..."; // 60 ky tu
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = sampleAnswer
};

var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"(1) GradeSubmission truc tiep -> submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");

// (2) Do kich thuoc JSON vs Protobuf
var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
var jsonReqBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}, jsonOptions));
var pbReqBytes = req.CalculateSize() + 5; // 5 byte khung gRPC

var jsonRepBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}, jsonOptions));
var pbRepBytes = reply.CalculateSize() + 5;

Console.WriteLine("\n(2) So kich thuoc noi dung goi tin");
Console.WriteLine($"    Yeu cau : JSON {jsonReqBytes} B | Protobuf {pbReqBytes} B ({pbReqBytes * 100.0 / jsonReqBytes:F1}%)");
Console.WriteLine($"    Phan hoi: JSON {jsonRepBytes} B | Protobuf {pbRepBytes} B ({pbRepBytes * 100.0 / jsonRepBytes:F1}%)");
Console.WriteLine($"    Tong    : JSON {jsonReqBytes + jsonRepBytes} B | Protobuf {pbReqBytes + pbRepBytes} B ({(pbReqBytes + pbRepBytes) * 100.0 / (jsonReqBytes + jsonRepBytes):F1}%)");
Console.WriteLine($"    Protobuf (hex): {Convert.ToHexString(req.ToByteArray())[..Math.Min(32, req.CalculateSize() * 2)]}...");

// (3) BT2: WatchSubmissions (server streaming) + (4) BT1: GetSubmissionHistory
Console.WriteLine("\n(3) BT2 - WatchSubmissions(SV001): server streaming");
using (var watchCts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
{
    using var watchCall = grading.WatchSubmissions(
        new WatchRequest { StudentId = "SV001" },
        cancellationToken: watchCts.Token);

    var receivedEvents = 0;
    var readTask = Task.Run(async () =>
    {
        try
        {
            await foreach (var rec in watchCall.ResponseStream.ReadAllAsync(watchCts.Token))
            {
                receivedEvents++;
                Console.WriteLine($"    [luong] bai {rec.SubmissionId} cua {rec.StudentId}: {rec.Score} diem luc {rec.GradedAt}");
                if (receivedEvents >= 1)
                {
                    watchCts.Cancel();
                }
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
        {
            // Stream cancelled after receiving live event.
        }
    });

    await Task.Delay(150);
    await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1003,
        AssignmentId = 1,
        StudentId = "SV001",
        AnswerText = new string('a', 85)
    });

    await readTask;
    Console.WriteLine($"    => luong nhan {receivedEvents} su kien (chi bai cua SV001), da huy luong.");
}

Console.WriteLine("\n(4) BT1 - GetSubmissionHistory(SV001)");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
foreach (var rec in history.Records)
{
    Console.WriteLine($"    bai {rec.SubmissionId}: {rec.Score} diem (luc {rec.GradedAt})");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"    student_id rong -> {ex.StatusCode} ({ex.Status.Detail})");
}

// (5) BT3: So sanh 100 lan goi REST vs gRPC (dem byte that tren socket)
Console.WriteLine("\n(5) BT3 - So sanh 100 lan goi cung chuc nang cham diem");
try
{
    const int iterations = 100;
    var restCounter = new SocketByteCounter();
    using var restHttp = new HttpClient(CreateCountingHandler(restCounter)) { BaseAddress = new Uri(restApiUrl) };

    // Warm-up 1 call before timing
    var warmup = await restHttp.PostAsJsonAsync("/api/grading", new
    {
        submissionId = 1,
        assignmentId = 1,
        studentId = "BENCH",
        answerText = sampleAnswer
    });
    warmup.EnsureSuccessStatusCode();
    restCounter.Reset();

    var swRest = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        var resp = await restHttp.PostAsJsonAsync("/api/grading", new
        {
            submissionId = 2000 + i,
            assignmentId = 1,
            studentId = "BENCH",
            answerText = sampleAnswer
        });
        resp.EnsureSuccessStatusCode();
    }
    swRest.Stop();

    var grpcCounter = new SocketByteCounter();
    using var grpcHttp = new HttpClient(CreateCountingHandler(grpcCounter));
    using var benchChannel = GrpcChannel.ForAddress(gradingUrl, new GrpcChannelOptions { HttpClient = grpcHttp });
    var benchClient = new GradingService.GradingServiceClient(benchChannel);

    // Warm-up 1 call before timing
    await benchClient.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = sampleAnswer
    });
    grpcCounter.Reset();

    var swGrpc = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        await benchClient.GradeSubmissionAsync(new GradeSubmissionRequest
        {
            SubmissionId = 2000 + i,
            AssignmentId = 1,
            StudentId = "BENCH",
            AnswerText = sampleAnswer
        });
    }
    swGrpc.Stop();

    var restTotal = restCounter.BytesSent + restCounter.BytesReceived;
    var grpcTotal = grpcCounter.BytesSent + grpcCounter.BytesReceived;
    Console.WriteLine($"    REST {restApiUrl,-22}: gui {restCounter.BytesSent} B, nhan {restCounter.BytesReceived} B, tong {restTotal} B ({swRest.ElapsedMilliseconds} ms)");
    Console.WriteLine($"    gRPC {gradingUrl,-22}: gui {grpcCounter.BytesSent} B, nhan {grpcCounter.BytesReceived} B, tong {grpcTotal} B ({swGrpc.ElapsedMilliseconds} ms)");
    Console.WriteLine($"    gRPC / REST (byte): {grpcTotal * 100.0 / restTotal:F1}%");
}
catch (Exception ex)
{
    Console.WriteLine($"    Bo qua benchmark REST vi khong ket noi duoc {restApiUrl}: {ex.Message}");
}

static SocketsHttpHandler CreateCountingHandler(SocketByteCounter counter)
{
    return new SocketsHttpHandler
    {
        ConnectCallback = async (ctx, ct) =>
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(ctx.DnsEndPoint, ct);
                return new CountingStream(new NetworkStream(socket, ownsSocket: true), counter);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    };
}

internal sealed class SocketByteCounter
{
    private long _sent;
    private long _received;

    public long BytesSent => Interlocked.Read(ref _sent);
    public long BytesReceived => Interlocked.Read(ref _received);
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
        inner.Write(buffer, offset, count);
        counter.AddSent(count);
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
    {
        await inner.WriteAsync(buffer, ct);
        counter.AddSent(buffer.Length);
    }

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}
