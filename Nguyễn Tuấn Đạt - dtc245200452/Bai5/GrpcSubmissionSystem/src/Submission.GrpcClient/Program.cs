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
var restBenchUrl = args.Length > 1 ? args[1] : "http://localhost:5102";

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

Console.WriteLine($"Ket noi truc tiep Grading.GrpcService tai: {gradingUrl}");
Console.WriteLine();

Console.WriteLine("=== (1) Goi gRPC truc tiep: GradeSubmission ===");
const string sampleAnswer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = sampleAnswer
};

var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine(
    $"SubmissionId={reply.SubmissionId}, Score={reply.Score}, Grader={reply.Grader}");
Console.WriteLine($"Feedback: {reply.Feedback}");

Console.WriteLine();
Console.WriteLine("=== (2) So kich thuoc noi dung goi tin (JSON vs Protobuf) ===");
var reqJson = JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}, jsonOptions);
var replyJson = JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}, jsonOptions);

var reqJsonBytes = Encoding.UTF8.GetByteCount(reqJson);
var reqProtoRawBytes = req.CalculateSize();
var reqGrpcFrameBytes = reqProtoRawBytes + 5;

var replyJsonBytes = Encoding.UTF8.GetByteCount(replyJson);
var replyProtoRawBytes = reply.CalculateSize();
var replyGrpcFrameBytes = replyProtoRawBytes + 5;

var totalJsonBytes = reqJsonBytes + replyJsonBytes;
var totalGrpcFrameBytes = reqGrpcFrameBytes + replyGrpcFrameBytes;

Console.WriteLine($"Yeu cau : JSON {reqJsonBytes,3} B | Protobuf {reqProtoRawBytes,2} B + 5 B khung = {reqGrpcFrameBytes,3} B ({reqGrpcFrameBytes * 100.0 / reqJsonBytes:F1}%)");
Console.WriteLine($"Phan hoi: JSON {replyJsonBytes,3} B | Protobuf {replyProtoRawBytes,2} B + 5 B khung = {replyGrpcFrameBytes,3} B ({replyGrpcFrameBytes * 100.0 / replyJsonBytes:F1}%)");
Console.WriteLine($"Tong    : JSON {totalJsonBytes,3} B | Protobuf {totalGrpcFrameBytes,3} B ({totalGrpcFrameBytes * 100.0 / totalJsonBytes:F1}%)");
var hex = Convert.ToHexString(req.ToByteArray());
Console.WriteLine($"Protobuf request (hex): {hex[..Math.Min(hex.Length, 48)]}...");

Console.WriteLine();
Console.WriteLine("=== (3) BT2 - WatchSubmissions(SV001): server streaming ===");
var receivedEvents = new List<GradeRecord>();
using (var watchCts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
{
    using var watchCall = grading.WatchSubmissions(
        new WatchRequest { StudentId = "SV001" },
        cancellationToken: watchCts.Token);

    var readerTask = Task.Run(async () =>
    {
        try
        {
            await foreach (var rec in watchCall.ResponseStream.ReadAllAsync(watchCts.Token))
            {
                receivedEvents.Add(rec);
                Console.WriteLine($"  [luong] bai {rec.SubmissionId} cua {rec.StudentId}: {rec.Score} diem luc {rec.GradedAt}");
                if (receivedEvents.Count >= 2)
                {
                    watchCts.Cancel();
                    break;
                }
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
        {
        }
        catch (OperationCanceledException)
        {
        }
    });

    await Task.Delay(250);

    await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1002,
        AssignmentId = 1,
        StudentId = "SV001",
        AnswerText = "gRPC dung HTTP/2 va Protobuf."
    });

    var sv002Reply = await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1003,
        AssignmentId = 1,
        StudentId = "SV002",
        AnswerText = "Bai nop cua SV002 co do dai tren bon muoi ky tu de dat tam diem."
    });
    Console.WriteLine($"  (da cham bai {sv002Reply.SubmissionId} cua SV002 -> {sv002Reply.Score} diem, KHONG day vao luong SV001)");

    await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1004,
        AssignmentId = 2,
        StudentId = "SV001",
        AnswerText = "gRPC ket hop HTTP/2 da kenh, nen header HPACK va dinh dang nhi phan Protobuf dua tren hop dong .proto chung."
    });

    await readerTask;
}
Console.WriteLine($"=> Luong WatchSubmissions(SV001) nhan dung {receivedEvents.Count} su kien (bo qua SV002), da huy luong.");

Console.WriteLine();
Console.WriteLine("=== (4) BT1 - GetSubmissionHistory ===");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"Lich su cham bai cua {history.StudentId} ({history.Records.Count} ban ghi):");
foreach (var rec in history.Records)
{
    Console.WriteLine($"  - bai {rec.SubmissionId} (BT {rec.AssignmentId}): {rec.Score} diem | {rec.GradedAt}");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"student_id rong -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

Console.WriteLine();
Console.WriteLine("=== (5) BT3 - So sanh 100 lan goi cung chuc nang cham diem ===");
await RunBenchmarkAsync(gradingUrl, restBenchUrl, jsonOptions);

static async Task RunBenchmarkAsync(string grpcUrl, string restUrl, JsonSerializerOptions jsonOptions)
{
    const int iterations = 100;
    const string benchAnswer = "gRPC dung hop dong .proto de tao client stub va server stub.";

    var benchProtoReq = new GradeSubmissionRequest
    {
        SubmissionId = 2000,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = benchAnswer
    };
    var benchRestPayload = new
    {
        submissionId = 2000,
        assignmentId = 1,
        studentId = "BENCH",
        answerText = benchAnswer
    };
    var oneJsonBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(benchRestPayload, jsonOptions));
    var oneProtoBytes = benchProtoReq.CalculateSize();

    var restCounter = new ByteCounter();
    using var restHandler = CreateCountingHandler(restCounter);
    using var restHttp = new HttpClient(restHandler) { BaseAddress = new Uri(restUrl) };

    try
    {
        using (var warm = await restHttp.PostAsJsonAsync("/api/grading", benchRestPayload, jsonOptions))
        {
            warm.EnsureSuccessStatusCode();
            _ = await warm.Content.ReadAsStringAsync();
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Khong ket noi duoc REST benchmark {restUrl}/api/grading: {ex.Message}");
        return;
    }

    restCounter.Reset();
    var restSw = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        using var resp = await restHttp.PostAsJsonAsync("/api/grading", benchRestPayload, jsonOptions);
        resp.EnsureSuccessStatusCode();
        _ = await resp.Content.ReadAsStringAsync();
    }
    restSw.Stop();
    var restSent = restCounter.Sent;
    var restRecv = restCounter.Received;
    var restTotal = restSent + restRecv;

    var grpcCounter = new ByteCounter();
    using var grpcHandler = CreateCountingHandler(grpcCounter);
    using var grpcHttp = new HttpClient(grpcHandler);
    using var benchChannel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpClient = grpcHttp,
        DisposeHttpClient = false
    });
    var benchClient = new GradingService.GradingServiceClient(benchChannel);

    _ = await benchClient.GradeSubmissionAsync(benchProtoReq);

    grpcCounter.Reset();
    var grpcSw = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        _ = await benchClient.GradeSubmissionAsync(benchProtoReq);
    }
    grpcSw.Stop();
    var grpcSent = grpcCounter.Sent;
    var grpcRecv = grpcCounter.Received;
    var grpcTotal = grpcSent + grpcRecv;

    Console.WriteLine($"Noi dung 1 yeu cau : JSON {oneJsonBytes} B | Protobuf {oneProtoBytes} B (+5 B khung = {oneProtoBytes + 5} B)");
    Console.WriteLine($"REST ({restUrl}) : gui {restSent,6} B, nhan {restRecv,6} B, tong {restTotal,6} B | {restSw.ElapsedMilliseconds,3} ms");
    Console.WriteLine($"gRPC ({grpcUrl}) : gui {grpcSent,6} B, nhan {grpcRecv,6} B, tong {grpcTotal,6} B | {grpcSw.ElapsedMilliseconds,3} ms");
    Console.WriteLine($"Ti le gRPC / REST (tong byte tren socket): {grpcTotal * 100.0 / restTotal:F1}%");
}

static SocketsHttpHandler CreateCountingHandler(ByteCounter counter) => new()
{
    EnableMultipleHttp2Connections = false,
    ConnectCallback = async (context, ct) =>
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(context.DnsEndPoint, ct);
            return new CountingStream(new NetworkStream(socket, ownsSocket: true), counter);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
};

file sealed class ByteCounter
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

file sealed class CountingStream(Stream inner, ByteCounter counter) : Stream
{
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length;
    public override long Position { get => inner.Position; set => inner.Position = value; }
    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken ct) => inner.FlushAsync(ct);
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);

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

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}
