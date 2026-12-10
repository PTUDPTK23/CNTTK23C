using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "http://localhost:5101";
var apiUrl = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);

var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

// 1. Goi GradeSubmission truc tiep qua gRPC
Console.WriteLine("=== 1. Goi GradeSubmission truc tiep ===");
var reply = await client.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"[gRPC] Bai {reply.SubmissionId}: {reply.Score} diem - {reply.Grader}");
Console.WriteLine($"       Feedback: {reply.Feedback}");

// 2. Do kich thuoc JSON vs Protobuf (1 goi tin)
Console.WriteLine("\n=== 2. So kich thuoc noi dung goi tin (JSON vs Protobuf) ===");
var jsonReq = JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
});
var jsonReqBytes = Encoding.UTF8.GetByteCount(jsonReq);
var pbReqBytes = req.CalculateSize() + 5; // 5 byte khung gRPC

var jsonRep = JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
});
var jsonRepBytes = Encoding.UTF8.GetByteCount(jsonRep);
var pbRepBytes = reply.CalculateSize() + 5;

Console.WriteLine($"  Yeu cau  : JSON {jsonReqBytes} B | Protobuf {pbReqBytes} B ({pbReqBytes * 100.0 / jsonReqBytes:F1}%)");
Console.WriteLine($"  Phan hoi : JSON {jsonRepBytes} B | Protobuf {pbRepBytes} B ({pbRepBytes * 100.0 / jsonRepBytes:F1}%)");
Console.WriteLine($"  Tong     : JSON {jsonReqBytes + jsonRepBytes} B | Protobuf {pbReqBytes + pbRepBytes} B ({(pbReqBytes + pbRepBytes) * 100.0 / (jsonReqBytes + jsonRepBytes):F1}%)");
Console.WriteLine($"  Protobuf (hex): {Convert.ToHexString(req.ToByteArray())}");

// 3. BT1: Kiem thu GetSubmissionHistory
Console.WriteLine("\n=== 3. BT1: GetSubmissionHistory ===");
var history = await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"Lich su cham bai cua {history.StudentId} ({history.Records.Count} bai):");
foreach (var r in history.Records)
{
    Console.WriteLine($"  - Bai {r.SubmissionId}: {r.Score} diem luc {r.GradedAt}");
}

try
{
    await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"Kiem tra student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}

// 4. BT2: Kiem thu WatchSubmissions (Server Streaming)
Console.WriteLine("\n=== 4. BT2: WatchSubmissions (Server Streaming cho SV001) ===");
using var watchCts = new CancellationTokenSource();
var watchReceived = 0;
var watchTask = Task.Run(async () =>
{
    try
    {
        using var call = client.WatchSubmissions(
            new WatchRequest { StudentId = "SV001" },
            cancellationToken: watchCts.Token);

        await foreach (var item in call.ResponseStream.ReadAllAsync(watchCts.Token))
        {
            watchReceived++;
            Console.WriteLine($"  [luong] bai {item.SubmissionId} cua {item.StudentId}: {item.Score} diem luc {item.GradedAt}");
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled) { }
    catch (OperationCanceledException) { }
});

await Task.Delay(200);
await client.GradeSubmissionAsync(new GradeSubmissionRequest { SubmissionId = 1002, AssignmentId = 1, StudentId = "SV001", AnswerText = "Cau tra loi ngan." });
await client.GradeSubmissionAsync(new GradeSubmissionRequest { SubmissionId = 1003, AssignmentId = 1, StudentId = "SV002", AnswerText = "Bai cua SV002 khong day vao luong SV001." });
await client.GradeSubmissionAsync(new GradeSubmissionRequest { SubmissionId = 1004, AssignmentId = 2, StudentId = "SV001", AnswerText = "gRPC su dung HTTP/2 va Protocol Buffers de giao tiep noi bo nhanh, gon, kieu du lieu chat che va ho tro streaming." });

await Task.Delay(300);
watchCts.Cancel();
await watchTask;
Console.WriteLine($"=> Luong nhan {watchReceived} su kien (chi bai cua SV001), da huy luong.");

// 5. BT3: Benchmark 100 lan goi REST vs gRPC (chay neu API cong 5000 dang mo)
Console.WriteLine("\n=== 5. BT3: So sanh 100 lan goi REST vs gRPC ===");
await RunBenchmarkAsync(gradingUrl, apiUrl, answer);

static async Task RunBenchmarkAsync(string grpcUrl, string restBaseUrl, string sampleAnswer)
{
    const int iterations = 100;
    var restCounter = new ByteCounter();
    using var restHandler = CreateCountingHandler(restCounter);
    using var httpClient = new HttpClient(restHandler) { BaseAddress = new Uri(restBaseUrl), Timeout = TimeSpan.FromSeconds(5) };

    var restPayload = new
    {
        submissionId = 9001,
        assignmentId = 1,
        studentId = "BENCH",
        answerText = sampleAnswer
    };

    try
    {
        // Warm-up 1 request
        var warmup = await httpClient.PostAsJsonAsync("/api/grading", restPayload);
        warmup.EnsureSuccessStatusCode();
    }
    catch
    {
        Console.WriteLine($"(Bo qua benchmark REST vi {restBaseUrl} chua chay. Chay Submission.GrpcApi de do ca 2.)");
        return;
    }

    restCounter.Reset();
    var swRest = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        using var resp = await httpClient.PostAsJsonAsync("/api/grading", restPayload);
        resp.EnsureSuccessStatusCode();
        _ = await resp.Content.ReadAsStringAsync();
    }
    swRest.Stop();

    var grpcCounter = new ByteCounter();
    using var grpcHandler = CreateCountingHandler(grpcCounter);
    using var grpcChannel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions { HttpHandler = grpcHandler });
    var grpcClient = new GradingService.GradingServiceClient(grpcChannel);
    var grpcReq = new GradeSubmissionRequest
    {
        SubmissionId = 9001,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = sampleAnswer
    };

    // Warm-up 1 call
    await grpcClient.GradeSubmissionAsync(grpcReq);
    grpcCounter.Reset();

    var swGrpc = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        await grpcClient.GradeSubmissionAsync(grpcReq);
    }
    swGrpc.Stop();

    var restTotal = restCounter.Sent + restCounter.Received;
    var grpcTotal = grpcCounter.Sent + grpcCounter.Received;
    Console.WriteLine($"  REST ({restBaseUrl}): gui {restCounter.Sent} B, nhan {restCounter.Received} B, tong {restTotal} B | {swRest.ElapsedMilliseconds} ms");
    Console.WriteLine($"  gRPC ({grpcUrl}): gui {grpcCounter.Sent} B, nhan {grpcCounter.Received} B, tong {grpcTotal} B | {swGrpc.ElapsedMilliseconds} ms");
    Console.WriteLine($"  Ty le byte gRPC / REST: {grpcTotal * 100.0 / restTotal:F1}%");
}

static SocketsHttpHandler CreateCountingHandler(ByteCounter counter) => new()
{
    ConnectCallback = async (ctx, ct) =>
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        await socket.ConnectAsync(ctx.DnsEndPoint, ct);
        return new CountingStream(new NetworkStream(socket, ownsSocket: true), counter);
    }
};

sealed class ByteCounter
{
    public long Sent;
    public long Received;
    public void Reset() { Sent = 0; Received = 0; }
}

sealed class CountingStream(Stream inner, ByteCounter counter) : Stream
{
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken ct) => inner.FlushAsync(ct);
    public override int Read(byte[] buffer, int offset, int count)
    {
        var n = inner.Read(buffer, offset, count);
        Interlocked.Add(ref counter.Received, n);
        return n;
    }
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        var n = await inner.ReadAsync(buffer, ct);
        Interlocked.Add(ref counter.Received, n);
        return n;
    }
    public override void Write(byte[] buffer, int offset, int count)
    {
        Interlocked.Add(ref counter.Sent, count);
        inner.Write(buffer, offset, count);
    }
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
    {
        Interlocked.Add(ref counter.Sent, buffer.Length);
        return inner.WriteAsync(buffer, ct);
    }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
}
