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

var reply = await grading.GradeSubmissionAsync(
    req,
    deadline: DateTime.UtcNow.AddSeconds(3));

Console.WriteLine($"(2) Ket qua cham bai truc tiep:");
Console.WriteLine($"    SubmissionId = {reply.SubmissionId}");
Console.WriteLine($"    Score        = {reply.Score}");
Console.WriteLine($"    Feedback     = {reply.Feedback}");
Console.WriteLine($"    Grader       = {reply.Grader}");

// Do kich thuoc noi dung goi tin: 5 byte khung gRPC + noi dung Protobuf
var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

var jsonReqBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}, jsonOpts));
var pbReqBytes = req.CalculateSize() + 5;

var jsonReplyBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}, jsonOpts));
var pbReplyBytes = reply.CalculateSize() + 5;

var jsonTotal = jsonReqBytes + jsonReplyBytes;
var pbTotal = pbReqBytes + pbReplyBytes;

Console.WriteLine();
Console.WriteLine("(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"    Yeu cau  : JSON {jsonReqBytes,3} B | Protobuf {pbReqBytes,3} B ({pbReqBytes * 100.0 / jsonReqBytes:F0}%)");
Console.WriteLine($"    Phan hoi : JSON {jsonReplyBytes,3} B | Protobuf {pbReplyBytes,3} B ({pbReplyBytes * 100.0 / jsonReplyBytes:F0}%)");
Console.WriteLine($"    Tong     : JSON {jsonTotal,3} B | Protobuf {pbTotal,3} B ({pbTotal * 100.0 / jsonTotal:F0}%)");
Console.WriteLine();
Console.WriteLine("Protobuf (hex, khong gom 5 byte khung):");
Console.WriteLine(Convert.ToHexString(req.ToByteArray()));

Console.WriteLine();
Console.WriteLine("(4) BT1 - GetSubmissionHistory(SV001):");
var history = await grading.GetSubmissionHistoryAsync(
    new HistoryRequest { StudentId = "SV001" },
    deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"    Tong so ban ghi cua {history.StudentId}: {history.Records.Count}");
foreach (var rec in history.Records)
{
    Console.WriteLine($"    - bai {rec.SubmissionId} (BT {rec.AssignmentId}): {rec.Score} diem luc {rec.GradedAt}");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"    student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}
