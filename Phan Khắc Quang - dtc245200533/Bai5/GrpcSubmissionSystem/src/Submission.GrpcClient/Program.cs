using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

Console.WriteLine($"(1) Ket noi truc tiep gRPC toi {gradingUrl}");

var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);
Console.WriteLine($"(2) Ket qua cham: bai {reply.SubmissionId} -> {reply.Score}/10 | {reply.Feedback} ({reply.Grader})");

// (3) Do kich thuoc JSON vs Protobuf (5 byte khung gRPC + noi dung Protobuf)
var pbReq = req.CalculateSize() + 5;
var jsReq = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));

var pbReply = reply.CalculateSize() + 5;
var jsReply = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine("\n(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"Yeu cau  : JSON {jsReq,4} | Protobuf {pbReq,3}");
Console.WriteLine($"Phan hoi : JSON {jsReply,4} | Protobuf {pbReply,3}");
Console.WriteLine($"Tong     : JSON {jsReq + jsReply,4} | Protobuf {pbReq + pbReply,3}");
var hex = Convert.ToHexString(req.ToByteArray());
Console.WriteLine($"Protobuf (hex): {hex[..Math.Min(hex.Length, 32)]}...");

// (4) BT2 - WatchSubmissions (server streaming)
Console.WriteLine("\n(4) BT2 - WatchSubmissions(SV001): server streaming");
using var watchCts = new CancellationTokenSource();
var watchCall = grading.WatchSubmissions(
    new WatchRequest { StudentId = "SV001" },
    cancellationToken: watchCts.Token);

var receivedCount = 0;
var watchTask = Task.Run(async () =>
{
    try
    {
        await foreach (var r in watchCall.ResponseStream.ReadAllAsync(watchCts.Token))
        {
            receivedCount++;
            Console.WriteLine($"  [luong] bai {r.SubmissionId} cua {r.StudentId}: {r.Score} diem luc {r.GradedAt}");
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled) { }
    catch (OperationCanceledException) { }
});

await Task.Delay(150);
// Gui 1 bai cua SV002 (luong SV001 khong nhan) va 1 bai cua SV001 (luong SV001 nhan)
await grading.GradeSubmissionAsync(new GradeSubmissionRequest
{
    SubmissionId = 1002,
    AssignmentId = 1,
    StudentId = "SV002",
    AnswerText = "gRPC dung hop dong .proto de tao client stub va server stub."
});
await grading.GradeSubmissionAsync(new GradeSubmissionRequest
{
    SubmissionId = 1003,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = "gRPC su dung HTTP/2 va Protocol Buffers voi hop dong .proto duy nhat de sinh ma client stub va server stub cho giao tiep noi bo."
});
await Task.Delay(250);
watchCts.Cancel();
await watchTask;
Console.WriteLine($"  => luong nhan {receivedCount} su kien (chi bai cua SV001), da huy luong.");

// (5) BT1 - GetSubmissionHistory
Console.WriteLine("\n(5) BT1 - GetSubmissionHistory(SV001):");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
foreach (var r in history.Records)
{
    Console.WriteLine($"  - bai {r.SubmissionId}: {r.Score} diem ({r.GradedAt})");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"  - student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}
