using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

Console.WriteLine($"(1) Goi truc tiep GradeSubmission toi {gradingUrl}");
var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"Ket qua: submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");
Console.WriteLine($"Feedback: {reply.Feedback}");
Console.WriteLine();

// (2) Do kich thuoc noi dung goi tin: JSON vs Protobuf (+ 5 byte khung gRPC)
var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

var reqJson = JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}, jsonOptions);
var reqJsonBytes = Encoding.UTF8.GetByteCount(reqJson);
var reqPbBytes = req.CalculateSize() + 5;

var replyJson = JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}, jsonOptions);
var replyJsonBytes = Encoding.UTF8.GetByteCount(replyJson);
var replyPbBytes = reply.CalculateSize() + 5;

Console.WriteLine("(2) So kich thuoc noi dung goi tin (byte)");
Console.WriteLine($"Yeu cau : JSON {reqJsonBytes,3} | Protobuf {reqPbBytes,3} ({reqPbBytes * 100.0 / reqJsonBytes:F1}%)");
Console.WriteLine($"Phan hoi: JSON {replyJsonBytes,3} | Protobuf {replyPbBytes,3} ({replyPbBytes * 100.0 / replyJsonBytes:F1}%)");
Console.WriteLine($"Tong    : JSON {reqJsonBytes + replyJsonBytes,3} | Protobuf {reqPbBytes + replyPbBytes,3} ({(reqPbBytes + replyPbBytes) * 100.0 / (reqJsonBytes + replyJsonBytes):F1}%)");
Console.WriteLine($"Protobuf (hex): {Convert.ToHexString(req.ToByteArray())}");
Console.WriteLine();

// (3) BT1: GetSubmissionHistory
Console.WriteLine("(3) BT1 - GetSubmissionHistory(SV001)");
var history = await grading.GetSubmissionHistoryAsync(
    new HistoryRequest { StudentId = "SV001" },
    deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"So bai da cham cua {history.StudentId}: {history.Records.Count}");
foreach (var rec in history.Records)
{
    Console.WriteLine($"  - bai {rec.SubmissionId} (BT {rec.AssignmentId}): {rec.Score} diem luc {rec.GradedAt}");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"student_id rong -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}
