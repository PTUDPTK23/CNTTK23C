using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

// Cach dung:
//   dotnet run --project src/Submission.GrpcClient                 -> demo
//   dotnet run --project src/Submission.GrpcClient -- watch        -> BT2
//   dotnet run --project src/Submission.GrpcClient -- notify       -> BT4
//   dotnet run --project src/Submission.GrpcClient -- bench        -> BT3
var command = args.Length > 0 ? args[0].ToLowerInvariant() : "demo";
var apiUrl = args.Length > 1 ? args[1] : "http://localhost:5000";
var gradingUrl = args.Length > 2 ? args[2] : "http://localhost:5101";

const string Answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var http = new HttpClient { BaseAddress = new Uri(apiUrl) };
using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);
var notifications = new NotificationService.NotificationServiceClient(channel);

switch (command)
{
    case "watch":
        await RunWatch();
        break;
    case "notify":
        await RunNotify();
        break;
    case "bench":
        await RunBench();
        break;
    default:
        await RunDemo();
        break;
}

// ---------------------------------------------------------------- DEMO (unary)
async Task RunDemo()
{
    Console.WriteLine("=== Submission.GrpcClient - demo ===");
    Console.WriteLine($"API : {apiUrl}   |   Grading : {gradingUrl}");
    Console.WriteLine();

    // 1. Goi thang gRPC (khong qua API) - chuong trinh van la mot "may khach".
    Console.WriteLine("[1] Goi gRPC truc tiep toi Grading.GrpcService");
    var request = new GradeSubmissionRequest
    {
        SubmissionId = 1001,
        AssignmentId = 1,
        StudentId = "SV001",
        AnswerText = Answer
    };

    var reply = await grading.GradeSubmissionAsync(request,
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"bai {reply.SubmissionId}: {reply.Score} diem - {reply.Grader}");
    Console.WriteLine($"feedback: {reply.Feedback}");
    Console.WriteLine();

    // 2. Di qua cua truoc REST cua Submission.GrpcApi.
    Console.WriteLine("[2] Di qua REST POST /api/submissions (JSON -> gRPC -> JSON)");
    var restResponse = await http.PostAsJsonAsync("/api/submissions", new
    {
        assignmentId = 2,
        studentId = "SV001",
        answerText = Answer
    });
    var restBody = await restResponse.Content.ReadAsStringAsync();
    Console.WriteLine($"HTTP {(int)restResponse.StatusCode}: {restBody}");
    Console.WriteLine();

    // 3. BT1: lich su cham bai.
    Console.WriteLine("[3] BT1 - GetSubmissionHistory(SV001)");
    var history = await grading.GetSubmissionHistoryAsync(
        new HistoryRequest { StudentId = "SV001" },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"student_id = {history.StudentId}, so ban ghi = {history.Records.Count}");
    foreach (var record in history.Records)
    {
        Console.WriteLine($"  - bai {record.SubmissionId} (assignment {record.AssignmentId}): " +
                          $"{record.Score} diem luc {record.GradedAt}");
    }
    Console.WriteLine();

    // 4. Loi nghiep vu: thieu student_id.
    Console.WriteLine("[4] BT1 - thieu student_id");
    try
    {
        await grading.GetSubmissionHistoryAsync(new HistoryRequest());
    }
    catch (RpcException ex)
    {
        Console.WriteLine($"GetSubmissionHistory(\"\") -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
    }
    Console.WriteLine();

    // 5. Do kich thuoc: cung mot bai nop, JSON so voi Protobuf.
    Console.WriteLine("[5] Do kich thuoc 1 yeu cau / 1 phan hoi");
    var requestJson = JsonSerializer.Serialize(new
    {
        submissionId = 1001,
        assignmentId = 1,
        studentId = "SV001",
        answerText = Answer
    });
    var replyJson = JsonSerializer.Serialize(new
    {
        submissionId = reply.SubmissionId,
        score = reply.Score,
        feedback = reply.Feedback,
        grader = reply.Grader
    });

    var jsonRequestBytes = Encoding.UTF8.GetByteCount(requestJson);
    var protobufRequestBytes = request.CalculateSize() + 5; // 5 byte khung gRPC
    var jsonReplyBytes = Encoding.UTF8.GetByteCount(replyJson);
    var protobufReplyBytes = reply.CalculateSize() + 5;

    Console.WriteLine($"Yeu cau  : JSON {jsonRequestBytes} byte | Protobuf {protobufRequestBytes} byte " +
                      $"({protobufRequestBytes * 100.0 / jsonRequestBytes:F0}%)");
    Console.WriteLine($"Phan hoi : JSON {jsonReplyBytes} byte | Protobuf {protobufReplyBytes} byte " +
                      $"({protobufReplyBytes * 100.0 / jsonReplyBytes:F0}%)");
    Console.WriteLine();
    Console.WriteLine("=== Ket thuc demo ===");
}

// ---------------------------------------------------------------- BT2: luong
async Task RunWatch()
{
    Console.WriteLine("=== BT2 - WatchSubmissions(SV001): server streaming ===");

    using var cts = new CancellationTokenSource();
    using var call = grading.WatchSubmissions(
        new WatchRequest { StudentId = "SV001" },
        cancellationToken: cts.Token);

    var received = 0;
    var reader = Task.Run(async () =>
    {
        try
        {
            await foreach (var record in call.ResponseStream.ReadAllAsync(cts.Token))
            {
                received++;
                Console.WriteLine($"[luong] bai {record.SubmissionId} cua {record.StudentId}: " +
                                  $"{record.Score} diem luc {record.GradedAt}");
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
        {
            // Huy luong chu dong: binh thuong.
        }
    });

    // Cho luong mo xong roi moi nop bai.
    await Task.Delay(500);

    Console.WriteLine("REST nop bai cho SV002 (khong duoc vao luong cua SV001)");
    await PostSubmission("SV002", 3);
    await Task.Delay(300);

    Console.WriteLine("REST nop bai cho SV001 (phai vao luong)");
    await PostSubmission("SV001", 3);
    await Task.Delay(300);

    Console.WriteLine("REST nop bai thu 2 cho SV001 (phai vao luong)");
    await PostSubmission("SV001", 3);

    var timeout = DateTime.UtcNow.AddSeconds(10);
    while (received < 2 && DateTime.UtcNow < timeout)
    {
        await Task.Delay(50);
    }

    cts.Cancel();
    await reader;
    Console.WriteLine($"=> luong nhan {received} su kien (chi bai cua SV001), da huy luong.");
}

async Task PostSubmission(string studentId, int assignmentId)
{
    var response = await http.PostAsJsonAsync("/api/submissions", new
    {
        assignmentId,
        studentId,
        answerText = Answer
    });
    var body = await response.Content.ReadAsStringAsync();
    Console.WriteLine($"POST /api/submissions ({studentId}) -> HTTP {(int)response.StatusCode} {body}");
}

// --------------------------------------------------------------- BT4: thong bao
async Task RunNotify()
{
    Console.WriteLine("=== BT4 - NotificationService: Send (unary) + Watch (server streaming) ===");

    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    using var call = notifications.WatchNotifications(
        new WatchNotificationsRequest { StudentId = "SV001" },
        cancellationToken: cts.Token);

    var reader = Task.Run(async () =>
    {
        try
        {
            await foreach (var item in call.ResponseStream.ReadAllAsync(cts.Token))
            {
                Console.WriteLine($"[thong bao] {item.Kind} cho {item.StudentId}: {item.Message} ({item.SentAt})");
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
        {
        }
    });

    await Task.Delay(500);

    var graded = await notifications.SendNotificationAsync(new SendNotificationRequest
    {
        Kind = NotificationKind.Graded,
        StudentId = "SV001",
        Message = "Bai 1001 da cham xong: 8 diem."
    });
    Console.WriteLine($"[gui] id={graded.NotificationId}, receivers={graded.Receivers}");

    var deadline = await notifications.SendNotificationAsync(new SendNotificationRequest
    {
        Kind = NotificationKind.Deadline,
        StudentId = "SV001",
        Message = "Con 24 gio de nop bai tap 5."
    });
    Console.WriteLine($"[gui] id={deadline.NotificationId}, receivers={deadline.Receivers}");

    // Thong bao cho SV002 khong duoc lot vao luong cua SV001.
    await notifications.SendNotificationAsync(new SendNotificationRequest
    {
        Kind = NotificationKind.Announcement,
        StudentId = "SV002",
        Message = "Lop hoc doi phong thi."
    });

    await Task.Delay(1000);
    cts.Cancel();
    await reader;

    try
    {
        await notifications.SendNotificationAsync(new SendNotificationRequest
        {
            Kind = NotificationKind.Unspecified,
            StudentId = "SV001",
            Message = "Thieu kind"
        });
    }
    catch (RpcException ex)
    {
        Console.WriteLine($"SendNotification(kind=0) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
    }
}

// ------------------------------------------------------- BT3: do byte 100 lan
async Task RunBench()
{
    Console.WriteLine("=== BT3 - So sanh REST va gRPC: 100 lan cham cung mot bai ===");

    var grpcCounter = new TrafficCounter();
    var restCounter = new TrafficCounter();

    using var grpcHandler = new SocketsHttpHandler
    {
        ConnectCallback = async (context, cancellationToken) =>
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
                return new CountingStream(new NetworkStream(socket, ownsSocket: true), grpcCounter);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    };

    using var restHandler = new SocketsHttpHandler
    {
        ConnectCallback = async (context, cancellationToken) =>
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
                return new CountingStream(new NetworkStream(socket, ownsSocket: true), restCounter);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    };

    using var benchChannel = GrpcChannel.ForAddress(gradingUrl,
        new GrpcChannelOptions { HttpHandler = grpcHandler });
    var benchGrpc = new GradingService.GradingServiceClient(benchChannel);
    using var benchHttp = new HttpClient(restHandler) { BaseAddress = new Uri(apiUrl) };

    var answer = Answer;
    var grpcRequest = new GradeSubmissionRequest
    {
        SubmissionId = 1001,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = answer
    };
    var jsonBody = JsonSerializer.Serialize(new
    {
        submissionId = 1001,
        assignmentId = 1,
        studentId = "BENCH",
        answerText = answer
    });

    // Khoi dong: 1 lan moi ben de mo ket noi / bat tay HTTP/2 truoc khi do.
    var warmupReply = await benchGrpc.GradeSubmissionAsync(grpcRequest);
    await benchHttp.PostAsync("/api/grading",
        new StringContent(jsonBody, Encoding.UTF8, "application/json"));

    grpcCounter.Reset();
    restCounter.Reset();

    var grpcWatch = Stopwatch.StartNew();
    for (var i = 0; i < 100; i++)
    {
        await benchGrpc.GradeSubmissionAsync(grpcRequest,
            deadline: DateTime.UtcNow.AddSeconds(5));
    }
    grpcWatch.Stop();

    var restWatch = Stopwatch.StartNew();
    for (var i = 0; i < 100; i++)
    {
        using var response = await benchHttp.PostAsync("/api/grading",
            new StringContent(jsonBody, Encoding.UTF8, "application/json"));
        await response.Content.ReadAsByteArrayAsync();
    }
    restWatch.Stop();

    var jsonRequestBytes = Encoding.UTF8.GetByteCount(jsonBody);
    var protobufRequestBytes = grpcRequest.CalculateSize() + 5;
    var jsonReplyBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
    {
        submissionId = warmupReply.SubmissionId,
        score = warmupReply.Score,
        feedback = warmupReply.Feedback,
        grader = warmupReply.Grader
    }));
    var protobufReplyBytes = warmupReply.CalculateSize() + 5;

    Console.WriteLine($"Noi dung 1 yeu cau : JSON {jsonRequestBytes} byte | Protobuf {protobufRequestBytes} byte");
    Console.WriteLine($"Noi dung 1 phan hoi: JSON {jsonReplyBytes} byte | Protobuf {protobufReplyBytes} byte");
    Console.WriteLine();
    Console.WriteLine($"REST :5000 gui {restCounter.Sent} B, nhan {restCounter.Received} B, " +
                      $"tong {restCounter.Total} B, {restWatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"gRPC :5101 gui {grpcCounter.Sent} B, nhan {grpcCounter.Received} B, " +
                      $"tong {grpcCounter.Total} B, {grpcWatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"gRPC / REST (byte): {grpcCounter.Total * 100.0 / restCounter.Total:F0}%");
    Console.WriteLine();
    Console.WriteLine("Ghi chu: gRPC gom header HTTP/2 + khung; REST gom header HTTP/1.1 + JSON.");
    Console.WriteLine("Goi tuan tu 100 lan tren cung may, thoi gian chi mang tinh tham khao.");
}

internal sealed class TrafficCounter
{
    private long _sent;
    private long _received;

    public long Sent => Interlocked.Read(ref _sent);
    public long Received => Interlocked.Read(ref _received);
    public long Total => Sent + Received;

    public void AddSent(int count) => Interlocked.Add(ref _sent, count);
    public void AddReceived(int count) => Interlocked.Add(ref _received, count);

    public void Reset()
    {
        Interlocked.Exchange(ref _sent, 0);
        Interlocked.Exchange(ref _received, 0);
    }
}

// Boc NetworkStream de dem byte thuc di tren socket (ca hai chieu).
internal sealed class CountingStream : Stream
{
    private readonly Stream _inner;
    private readonly TrafficCounter _counter;

    public CountingStream(Stream inner, TrafficCounter counter)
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
        _counter.AddReceived(read);
        return read;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await _inner.ReadAsync(buffer, cancellationToken);
        _counter.AddReceived(read);
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Write(byte[] buffer, int offset, int count)
    {
        _inner.Write(buffer, offset, count);
        _counter.AddSent(count);
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await _inner.WriteAsync(buffer, cancellationToken);
        _counter.AddSent(buffer.Length);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
    public override void SetLength(long value) => _inner.SetLength(value);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
