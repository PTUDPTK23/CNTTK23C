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

// (1) Goi gRPC truc tiep (unary)
Console.WriteLine($"(1) Goi gRPC truc tiep den {gradingUrl}");
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};
var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"  Ket qua: submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");
Console.WriteLine($"  Feedback: {reply.Feedback}");

// (2) Do kich thuoc noi dung goi tin: JSON vs Protobuf
Console.WriteLine("\n(2) So kich thuoc noi dung goi tin");
var reqJsonBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));
var reqProtoBytes = req.CalculateSize() + 5; // 5 byte khung gRPC (1 byte nen + 4 byte do dai)

var repJsonBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));
var repProtoBytes = reply.CalculateSize() + 5;

var totalJson = reqJsonBytes + repJsonBytes;
var totalProto = reqProtoBytes + repProtoBytes;
Console.WriteLine($"  Yeu cau : JSON {reqJsonBytes} B | Protobuf {reqProtoBytes} B ({reqProtoBytes * 100.0 / reqJsonBytes:F1}%)");
Console.WriteLine($"  Phan hoi: JSON {repJsonBytes} B | Protobuf {repProtoBytes} B ({repProtoBytes * 100.0 / repJsonBytes:F1}%)");
Console.WriteLine($"  Tong    : JSON {totalJson} B | Protobuf {totalProto} B ({totalProto * 100.0 / totalJson:F1}%)");
Console.WriteLine($"  Protobuf (hex): {Convert.ToHexString(req.ToByteArray())}");

// (3) BT2 - WatchSubmissions (server streaming)
Console.WriteLine("\n(3) BT2 - WatchSubmissions(SV001): server streaming");
using var watchCts = new CancellationTokenSource();
using var watchCall = grading.WatchSubmissions(
    new WatchRequest { StudentId = "SV001" },
    cancellationToken: watchCts.Token);

var streamEvents = new List<GradeRecord>();
var watchTask = Task.Run(async () =>
{
    try
    {
        await foreach (var record in watchCall.ResponseStream.ReadAllAsync(watchCts.Token))
        {
            streamEvents.Add(record);
            Console.WriteLine($"  [luong] bai {record.SubmissionId} cua {record.StudentId}: {record.Score} diem luc {record.GradedAt}");
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
    {
        // Stream cancelled cleanly
    }
});

// Cho subscriber dang ky xong truoc khi day su kien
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
    AssignmentId = 2,
    StudentId = "SV001",
    AnswerText = "Bai nop dai hon 80 ky tu de dat diem toi da 10 trong bai tap WatchSubmissions va lich su cham."
});
await Task.Delay(200);
watchCts.Cancel();
await watchTask;
Console.WriteLine($"  => luong nhan {streamEvents.Count} su kien (chi bai cua SV001), da huy luong.");

// (4) BT1 - GetSubmissionHistory (unary tra repeated)
Console.WriteLine("\n(4) BT1 - GetSubmissionHistory(SV001)");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
foreach (var rec in history.Records)
{
    Console.WriteLine($"  bai {rec.SubmissionId} (BT {rec.AssignmentId}): {rec.Score} diem luc {rec.GradedAt}");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"  student_id rong -> {ex.StatusCode} ({ex.Status.Detail})");
}

// (5) BT3 - So sanh 100 lan goi REST vs gRPC (dem byte that tren socket)
Console.WriteLine($"\n(5) BT3 - So sanh 100 lan goi cung chuc nang cham diem (REST {restApiUrl} vs gRPC {gradingUrl})");
var benchAnswer = "gRPC dung hop dong .proto de tao client stub va server stub.";

var restCounter = new SocketByteCounter();
using var restHandler = CreateCountingHandler(restCounter);
using var restHttp = new HttpClient(restHandler) { BaseAddress = new Uri(restApiUrl) };

try
{
    // Warmup 1 lan de mo ket noi va JIT
    var warmupPayload = new { submissionId = 9000, assignmentId = 1, studentId = "BENCH", answerText = benchAnswer };
    var warmupResp = await restHttp.PostAsJsonAsync("/api/grading", warmupPayload);
    warmupResp.EnsureSuccessStatusCode();

    restCounter.Reset();
    var swRest = Stopwatch.StartNew();
    for (var i = 1; i <= 100; i++)
    {
        var resp = await restHttp.PostAsJsonAsync("/api/grading", new
        {
            submissionId = 9000 + i,
            assignmentId = 1,
            studentId = "BENCH",
            answerText = benchAnswer
        });
        resp.EnsureSuccessStatusCode();
        _ = await resp.Content.ReadAsByteArrayAsync();
    }
    swRest.Stop();
    var (restSent, restRecv) = restCounter.Snapshot();

    var grpcCounter = new SocketByteCounter();
    using var grpcHandler = CreateCountingHandler(grpcCounter);
    using var benchChannel = GrpcChannel.ForAddress(gradingUrl, new GrpcChannelOptions { HttpHandler = grpcHandler });
    var benchGrpc = new GradingService.GradingServiceClient(benchChannel);

    // Warmup 1 lan
    await benchGrpc.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 9000,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = benchAnswer
    });

    grpcCounter.Reset();
    var swGrpc = Stopwatch.StartNew();
    for (var i = 1; i <= 100; i++)
    {
        await benchGrpc.GradeSubmissionAsync(new GradeSubmissionRequest
        {
            SubmissionId = 9000 + i,
            AssignmentId = 1,
            StudentId = "BENCH",
            AnswerText = benchAnswer
        });
    }
    swGrpc.Stop();
    var (grpcSent, grpcRecv) = grpcCounter.Snapshot();

    var restTotal = restSent + restRecv;
    var grpcTotal = grpcSent + grpcRecv;
    Console.WriteLine($"  REST {restApiUrl} : gui {restSent} B, nhan {restRecv} B, tong {restTotal} B, thoi gian {swRest.Elapsed.TotalMilliseconds:F2} ms");
    Console.WriteLine($"  gRPC {gradingUrl} : gui {grpcSent} B, nhan {grpcRecv} B, tong {grpcTotal} B, thoi gian {swGrpc.Elapsed.TotalMilliseconds:F2} ms");
    Console.WriteLine($"  gRPC / REST (byte) : {grpcTotal * 100.0 / restTotal:F1}%");
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"  Khong ket noi duoc REST API tai {restApiUrl} de chay BT3: {ex.Message}");
}

static SocketsHttpHandler CreateCountingHandler(SocketByteCounter counter)
{
    return new SocketsHttpHandler
    {
        ConnectCallback = async (context, cancellationToken) =>
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
            var netStream = new NetworkStream(socket, ownsSocket: true);
            return new CountingStream(netStream, counter);
        }
    };
}

sealed class SocketByteCounter
{
    private long _sent;
    private long _received;

    public void AddSent(int count) => Interlocked.Add(ref _sent, count);
    public void AddReceived(int count) => Interlocked.Add(ref _received, count);

    public void Reset()
    {
        Interlocked.Exchange(ref _sent, 0);
        Interlocked.Exchange(ref _received, 0);
    }

    public (long Sent, long Received) Snapshot() =>
        (Interlocked.Read(ref _sent), Interlocked.Read(ref _received));
}

sealed class CountingStream : Stream
{
    private readonly Stream _inner;
    private readonly SocketByteCounter _counter;

    public CountingStream(Stream inner, SocketByteCounter counter)
    {
        _inner = inner;
        _counter = counter;
    }

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => _inner.CanWrite;
    public override long Length => _inner.Length;
    public override long Position
    {
        get => _inner.Position;
        set => _inner.Position = value;
    }

    public override void Flush() => _inner.Flush();
    public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _inner.Read(buffer, offset, count);
        if (read > 0) _counter.AddReceived(read);
        return read;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var read = await _inner.ReadAsync(buffer, offset, count, cancellationToken);
        if (read > 0) _counter.AddReceived(read);
        return read;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await _inner.ReadAsync(buffer, cancellationToken);
        if (read > 0) _counter.AddReceived(read);
        return read;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        _counter.AddSent(count);
        _inner.Write(buffer, offset, count);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        _counter.AddSent(count);
        return _inner.WriteAsync(buffer, offset, count, cancellationToken);
    }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        _counter.AddSent(buffer.Length);
        return _inner.WriteAsync(buffer, cancellationToken);
    }

    public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
    public override void SetLength(long value) => _inner.SetLength(value);

    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }
}
