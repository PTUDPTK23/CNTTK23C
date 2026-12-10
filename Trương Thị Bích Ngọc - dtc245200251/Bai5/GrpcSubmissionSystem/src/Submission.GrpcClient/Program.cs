using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

Console.WriteLine($"(1) Ket noi truc tiep toi Grading.GrpcService tai {gradingUrl}");

var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(
    req,
    deadline: DateTime.UtcNow.AddSeconds(3));

Console.WriteLine($"(2) Ket qua cham truc tiep: submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");
Console.WriteLine($"    Feedback: {reply.Feedback}");

// (3) So kich thuoc noi dung goi tin: 5 byte khung gRPC + noi dung Protobuf
var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
var reqJsonBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}, jsonOptions));
var reqProtoBytes = req.CalculateSize() + 5;

var replyJsonBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}, jsonOptions));
var replyProtoBytes = reply.CalculateSize() + 5;

Console.WriteLine("\n(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"  Yeu cau : JSON {reqJsonBytes,3} B | Protobuf {reqProtoBytes,3} B");
Console.WriteLine($"  Phan hoi: JSON {replyJsonBytes,3} B | Protobuf {replyProtoBytes,3} B");
Console.WriteLine($"  Tong    : JSON {reqJsonBytes + replyJsonBytes,3} B | Protobuf {reqProtoBytes + replyProtoBytes,3} B");

var hex = Convert.ToHexString(req.ToByteArray());
Console.WriteLine($"\nProtobuf (hex, {req.CalculateSize()} B payload): {hex[..Math.Min(48, hex.Length)]}...");

// (4) BT1: GetSubmissionHistory
Console.WriteLine("\n(4) BT1 - GetSubmissionHistory(SV001):");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
foreach (var rec in history.Records)
{
    Console.WriteLine($"  - bai {rec.SubmissionId}: {rec.Score} diem ({rec.GradedAt})");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"  - student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}

// (5) BT2: WatchSubmissions (server streaming)
Console.WriteLine("\n(5) BT2 - WatchSubmissions(SV001) trong 1.5 giay:");
using var watchCts = new CancellationTokenSource();
using var watchCall = grading.WatchSubmissions(
    new WatchRequest { StudentId = "SV001" },
    cancellationToken: watchCts.Token);

var watchTask = Task.Run(async () =>
{
    try
    {
        await foreach (var item in watchCall.ResponseStream.ReadAllAsync(watchCts.Token))
        {
            Console.WriteLine($"  [luong] bai {item.SubmissionId} cua {item.StudentId}: {item.Score} diem luc {item.GradedAt}");
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled) { }
    catch (OperationCanceledException) { }
});

await Task.Delay(200);
await grading.GradeSubmissionAsync(new GradeSubmissionRequest
{
    SubmissionId = 1002,
    AssignmentId = 1,
    StudentId = "SV002",
    AnswerText = "Bai cua SV002 khong di vao luong cua SV001."
});
await grading.GradeSubmissionAsync(new GradeSubmissionRequest
{
    SubmissionId = 1003,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = "gRPC server streaming cho phep day tung ban ghi moi khi vua cham xong bai nop."
});

await Task.Delay(300);
watchCts.Cancel();
await watchTask;
Console.WriteLine("  => Da huy luong WatchSubmissions.");
