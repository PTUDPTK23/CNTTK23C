using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

// 1. Gọi chấm bài trực tiếp qua gRPC (Unary)
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);
Console.WriteLine($"Ket qua cham truc tiep: Score = {reply.Score}, Grader = {reply.Grader}");

// 2. Đo kích thước gói tin JSON so với Protobuf (Bước 7)
var pbReqBytes = req.CalculateSize() + 5; // 5 byte khung gRPC + nội dung Protobuf
var jsReqBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));

var pbRepBytes = reply.CalculateSize() + 5;
var jsRepBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine("\nSo kich thuoc noi dung goi tin (byte):");
Console.WriteLine($"Yeu cau : JSON {jsReqBytes} | Protobuf {pbReqBytes}");
Console.WriteLine($"Phan hoi: JSON {jsRepBytes} | Protobuf {pbRepBytes}");
Console.WriteLine($"Tong    : JSON {jsReqBytes + jsRepBytes} | Protobuf {pbReqBytes + pbRepBytes}");
Console.WriteLine($"Protobuf (hex): {Convert.ToHexString(req.ToByteArray())}");

// 3. Kiểm thử BT1: Lấy lịch sử chấm bài (GetSubmissionHistory)
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"\nLich su cham bai ({history.StudentId}): {history.Records.Count} bai");
foreach (var r in history.Records)
{
    Console.WriteLine($"- Bai {r.SubmissionId}: {r.Score} diem ({r.GradedAt})");
}

// 4. Kiểm thử trường hợp thiếu student_id -> InvalidArgument
try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"student_id rong -> {ex.StatusCode} ({ex.Status.Detail})");
}
