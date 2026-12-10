using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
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

var reply = await client.GradeSubmissionAsync(req);

// Đo kích thước gói tin (5 byte khung gRPC + nội dung Protobuf)
var pbReqSize = req.CalculateSize() + 5;
var jsReqSize = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));

var pbRepSize = reply.CalculateSize() + 5;
var jsRepSize = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine("So kich thuoc noi dung goi tin:");
Console.WriteLine($"Yeu cau : JSON {jsReqSize} B | Protobuf {pbReqSize} B");
Console.WriteLine($"Phan hoi: JSON {jsRepSize} B | Protobuf {pbRepSize} B");
Console.WriteLine($"Tong    : JSON {jsReqSize + jsRepSize} B | Protobuf {pbReqSize + pbRepSize} B");

// Kiểm tra BT1: Lấy lịch sử chấm bài
var history = await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"\nLich su cua {history.StudentId}: {history.Records.Count} bai nop.");
foreach (var r in history.Records)
{
    Console.WriteLine($"- Bai {r.SubmissionId}: {r.Score} diem ({r.Feedback})");
}