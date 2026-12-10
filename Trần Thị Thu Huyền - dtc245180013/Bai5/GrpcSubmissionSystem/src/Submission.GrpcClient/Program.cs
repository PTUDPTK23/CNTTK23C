using System.Text;
using System.Text.Json;
using System.Diagnostics;
using EduSubmit.Grpc;
using EduSubmit.Notifications;
using Google.Protobuf;
using Grpc.Net.Client;

var gradingUrl = args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal)) ?? "http://localhost:5101";
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var historyOption = Array.IndexOf(args, "--history");
if (historyOption >= 0 && args.Length > historyOption + 1)
{
    var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = args[historyOption + 1] });
    Console.WriteLine($"Lich su cua {history.StudentId}: {history.Records.Count} bai");
    foreach (var record in history.Records)
        Console.WriteLine($"  #{record.SubmissionId}, bai {record.AssignmentId}: {record.Score} diem ({record.GradedAt}) - {record.Feedback}");
    return;
}

var watchOption = Array.IndexOf(args, "--watch");
if (watchOption >= 0 && args.Length > watchOption + 1)
{
    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
    Console.WriteLine($"Dang theo doi bai vua cham cua {args[watchOption + 1]} (Ctrl+C de dung)...");
    using var call = grading.WatchSubmissions(new WatchRequest { StudentId = args[watchOption + 1] }, cancellationToken: cts.Token);
    try
    {
        while (await call.ResponseStream.MoveNext(cts.Token))
        {
            var record = call.ResponseStream.Current;
            Console.WriteLine($"#{record.SubmissionId}: {record.Score} diem luc {record.GradedAt}");
        }
    }
    catch (OperationCanceledException) { }
    return;
}

var notifyOption = Array.IndexOf(args, "--notify");
if (notifyOption >= 0 && args.Length > notifyOption + 2)
{
    var notifications = new NotificationService.NotificationServiceClient(channel);
    var notificationReply = await notifications.SendNotificationAsync(new SendNotificationRequest
    {
        StudentId = args[notifyOption + 1], Message = string.Join(' ', args.Skip(notifyOption + 2))
    });
    Console.WriteLine($"Thong bao duoc chap nhan: {notificationReply.Accepted}");
    return;
}

var watchNotificationsOption = Array.IndexOf(args, "--watch-notifications");
if (watchNotificationsOption >= 0 && args.Length > watchNotificationsOption + 1)
{
    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
    var notifications = new NotificationService.NotificationServiceClient(channel);
    Console.WriteLine($"Dang theo doi thong bao cua {args[watchNotificationsOption + 1]} (Ctrl+C de dung)...");
    using var call = notifications.WatchNotifications(new WatchNotificationsRequest { StudentId = args[watchNotificationsOption + 1] }, cancellationToken: cts.Token);
    try
    {
        while (await call.ResponseStream.MoveNext(cts.Token))
        {
            var item = call.ResponseStream.Current;
            Console.WriteLine($"[{item.SentAt}] {item.Message}");
        }
    }
    catch (OperationCanceledException) { }
    return;
}

var benchmarkOption = Array.IndexOf(args, "--benchmark");
if (benchmarkOption >= 0)
{
    const int iterations = 100;
    var httpUrl = args.Length > benchmarkOption + 1 && !args[benchmarkOption + 1].StartsWith("--", StringComparison.Ordinal)
        ? args[benchmarkOption + 1] : "http://localhost:5000";
    using var http = new HttpClient();
    long restBytes = 0;
    var restWatch = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        var payload = new { submissionId = 2000 + i, assignmentId = 1, studentId = "SV-BENCH", answerText = answer };
        var json = JsonSerializer.Serialize(payload);
        restBytes += Encoding.UTF8.GetByteCount(json);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await http.PostAsync($"{httpUrl}/api/grading", content);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        restBytes += Encoding.UTF8.GetByteCount(body);
    }
    restWatch.Stop();

    long grpcBytes = 0;
    var grpcWatch = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        var request = new GradeSubmissionRequest
        {
            SubmissionId = 2000 + i, AssignmentId = 1, StudentId = "SV-BENCH", AnswerText = answer
        };
        var response = await grading.GradeSubmissionAsync(request);
        grpcBytes += request.CalculateSize() + 5 + response.CalculateSize() + 5;
    }
    grpcWatch.Stop();
    Console.WriteLine($"So sanh {iterations} lan (byte payload xap xi, bao gom khung gRPC 5 byte moi chieu):");
    Console.WriteLine($"REST  : {restBytes} B, {restWatch.Elapsed.TotalMilliseconds:F1} ms tong, {restWatch.Elapsed.TotalMilliseconds / iterations:F2} ms/lan");
    Console.WriteLine($"gRPC  : {grpcBytes} B, {grpcWatch.Elapsed.TotalMilliseconds:F1} ms tong, {grpcWatch.Elapsed.TotalMilliseconds / iterations:F2} ms/lan");
    Console.WriteLine("Thoi gian gom ca chi phi ket noi/HTTP; chay lai nhieu lan de giam anh huong lan dau.");
    return;
}

var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);
Console.WriteLine($"(1) Ket qua gRPC: submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");
Console.WriteLine($"(2) Feedback: {reply.Feedback}");

// Do kich thuoc goi tin: 5 byte khung gRPC + noi dung Protobuf vs JSON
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

Console.WriteLine("\n(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"  Yeu cau : JSON {reqJson} B | Protobuf {reqPb} B ({reqPb * 100.0 / reqJson:F1}%)");
Console.WriteLine($"  Phan hoi: JSON {repJson} B | Protobuf {repPb} B ({repPb * 100.0 / repJson:F1}%)");
Console.WriteLine($"  Tong    : JSON {reqJson + repJson} B | Protobuf {reqPb + repPb} B ({(reqPb + repPb) * 100.0 / (reqJson + repJson):F1}%)");

var hex = BitConverter.ToString(req.ToByteArray()).Replace("-", "");
Console.WriteLine($"\nProtobuf (hex): {hex}");
