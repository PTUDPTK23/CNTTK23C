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
var apiUrl = args.Length > 1 ? args[1] : "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

Console.WriteLine("(1) Goi truc tiep GradeSubmission qua gRPC");
const string answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"  submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");
Console.WriteLine($"  feedback={reply.Feedback}");

Console.WriteLine("\n(2) So kich thuoc noi dung goi tin (JSON vs Protobuf)");
var jsonReq = JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
});
var jsonReply = JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
});

var reqJsonBytes = Encoding.UTF8.GetByteCount(jsonReq);
var reqPbBytes = req.CalculateSize() + 5;
var replyJsonBytes = Encoding.UTF8.GetByteCount(jsonReply);
var replyPbBytes = reply.CalculateSize() + 5;

Console.WriteLine($"  Yeu cau : JSON {reqJsonBytes,3} B | Protobuf {reqPbBytes,3} B ({reqPbBytes * 100.0 / reqJsonBytes:F0}%)");
Console.WriteLine($"  Phan hoi: JSON {replyJsonBytes,3} B | Protobuf {replyPbBytes,3} B ({replyPbBytes * 100.0 / replyJsonBytes:F0}%)");
Console.WriteLine($"  Tong    : JSON {reqJsonBytes + replyJsonBytes,3} B | Protobuf {reqPbBytes + replyPbBytes,3} B");
Console.WriteLine($"  Protobuf (hex): {Convert.ToHexString(req.ToByteArray())[..Math.Min(40, req.CalculateSize() * 2)]}...");

Console.WriteLine("\n(3) BT1 - GetSubmissionHistory");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"  Lich su cua {history.StudentId}: {history.Records.Count} ban ghi");
foreach (var rec in history.Records)
{
    Console.WriteLine($"    bai {rec.SubmissionId}: {rec.Score} diem luc {rec.GradedAt}");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"  student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}

Console.WriteLine("\n(4) BT2 - WatchSubmissions (server streaming)");
using (var watchCts = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
{
    using var watchCall = grading.WatchSubmissions(
        new WatchRequest { StudentId = "SV001" },
        cancellationToken: watchCts.Token);

    var readerTask = Task.Run(async () =>
    {
        try
        {
            await foreach (var item in watchCall.ResponseStream.ReadAllAsync(watchCts.Token))
            {
                Console.WriteLine($"  [luong] bai {item.SubmissionId} cua {item.StudentId}: {item.Score} diem luc {item.GradedAt}");
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
        {
            // Expected when watchCts cancels after demo.
        }
    });

    await Task.Delay(150);
    await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1002,
        AssignmentId = 1,
        StudentId = "SV002",
        AnswerText = "Day la bai nop cua SV002, se khong vao luong SV001."
    });
    await grading.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1003,
        AssignmentId = 2,
        StudentId = "SV001",
        AnswerText = new string('a', 85)
    });

    await Task.Delay(250);
    watchCts.Cancel();
    await readerTask;
    Console.WriteLine("  => Da huy luong watch sau khi nhan su kien cua SV001.");
}

Console.WriteLine("\n(5) BT3 - So sanh 100 lan goi REST vs gRPC (cung logic cham)");
try
{
    var restCounter = new ByteCounter();
    using var restHandler = CreateCountingHandler(restCounter);
    using var restHttp = new HttpClient(restHandler) { BaseAddress = new Uri(apiUrl) };

    var grpcCounter = new ByteCounter();
    using var grpcHandler = CreateCountingHandler(grpcCounter);
    using var grpcBenchChannel = GrpcChannel.ForAddress(gradingUrl, new GrpcChannelOptions { HttpHandler = grpcHandler });
    var grpcBenchClient = new GradingService.GradingServiceClient(grpcBenchChannel);

    var warmupRest = await restHttp.PostAsJsonAsync("/api/grading", new
    {
        submissionId = 1,
        assignmentId = 1,
        studentId = "BENCH",
        answerText = answer
    });
    warmupRest.EnsureSuccessStatusCode();
    await grpcBenchClient.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 1,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = answer
    });

    restCounter.Reset();
    var swRest = Stopwatch.StartNew();
    for (var i = 0; i < 100; i++)
    {
        var resp = await restHttp.PostAsJsonAsync("/api/grading", new
        {
            submissionId = 2000 + i,
            assignmentId = 1,
            studentId = "BENCH",
            answerText = answer
        });
        resp.EnsureSuccessStatusCode();
    }
    swRest.Stop();

    grpcCounter.Reset();
    var swGrpc = Stopwatch.StartNew();
    for (var i = 0; i < 100; i++)
    {
        await grpcBenchClient.GradeSubmissionAsync(new GradeSubmissionRequest
        {
            SubmissionId = 2000 + i,
            AssignmentId = 1,
            StudentId = "BENCH",
            AnswerText = answer
        });
    }
    swGrpc.Stop();

    var restTotal = restCounter.Sent + restCounter.Received;
    var grpcTotal = grpcCounter.Sent + grpcCounter.Received;
    Console.WriteLine($"  REST {apiUrl}: gui {restCounter.Sent} B, nhan {restCounter.Received} B, tong {restTotal} B ({swRest.ElapsedMilliseconds} ms)");
    Console.WriteLine($"  gRPC {gradingUrl}: gui {grpcCounter.Sent} B, nhan {grpcCounter.Received} B, tong {grpcTotal} B ({swGrpc.ElapsedMilliseconds} ms)");
    if (restTotal > 0)
    {
        Console.WriteLine($"  gRPC / REST (byte): {grpcTotal * 100.0 / restTotal:F0}%");
    }
}
catch (Exception ex)
{
    Console.WriteLine($"  Bo qua benchmark 100 lan vi chua ket noi duoc {apiUrl}: {ex.Message}");
}

static SocketsHttpHandler CreateCountingHandler(ByteCounter counter) => new()
{
    ConnectCallback = async (context, cancellationToken) =>
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
        var netStream = new NetworkStream(socket, ownsSocket: true);
        return new CountingStream(netStream, counter);
    }
};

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
    public override long Position { get => inner.Position; set => inner.Position = value; }
    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);

    public override int Read(byte[] buffer, int offset, int count)
    {
        var n = inner.Read(buffer, offset, count);
        if (n > 0) counter.AddReceived(n);
        return n;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var n = await inner.ReadAsync(buffer, cancellationToken);
        if (n > 0) counter.AddReceived(n);
        return n;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        counter.AddSent(count);
        inner.Write(buffer, offset, count);
    }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        counter.AddSent(buffer.Length);
        return inner.WriteAsync(buffer, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}
