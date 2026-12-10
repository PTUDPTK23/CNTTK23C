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

var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"(1) Ket qua cham bai: submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");

// (2) Do kich thuoc JSON vs Protobuf
var pbReq = req.CalculateSize() + 5;
var jsReq = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));
var pbRep = reply.CalculateSize() + 5;
var jsRep = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine("\n(2) So kich thuoc noi dung goi tin");
Console.WriteLine($"Yeu cau : JSON {jsReq} | Protobuf {pbReq}");
Console.WriteLine($"Phan hoi : JSON {jsRep} | Protobuf {pbRep}");
Console.WriteLine($"Tong     : JSON {jsReq + jsRep} | Protobuf {pbReq + pbRep}");
Console.WriteLine($"Protobuf (hex): {Convert.ToHexString(req.ToByteArray())[..30]}...");

// (3) BT1: GetSubmissionHistory
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"\n(3) BT1 - GetSubmissionHistory(SV001): {history.Records.Count} ban ghi");
foreach (var r in history.Records)
{
    Console.WriteLine($"  bai {r.SubmissionId}: {r.Score} diem ({r.GradedAt})");
}
try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"  student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}
