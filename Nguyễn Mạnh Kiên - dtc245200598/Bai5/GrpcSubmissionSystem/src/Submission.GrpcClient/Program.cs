using System.Diagnostics;
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

// 1. Gọi trực tiếp gRPC và đo kích thước gói tin JSON vs Protobuf (Trang 58)
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);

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

Console.WriteLine("So kich thuoc noi dung goi tin:");
Console.WriteLine($"Yeu cau : JSON {jsReq} B | Protobuf {pbReq} B");
Console.WriteLine($"Phan hoi: JSON {jsRep} B | Protobuf {pbRep} B");
Console.WriteLine($"Tong    : JSON {jsReq + jsRep} B | Protobuf {pbReq + pbRep} B");

// 2. Đo thời gian 100 lần gọi liên tiếp
var benchReq = new GradeSubmissionRequest
{
    SubmissionId = 9999,
    AssignmentId = 1,
    StudentId = "BENCH",
    AnswerText = answer
};
var sw = Stopwatch.StartNew();
for (int i = 0; i < 100; i++)
{
    await grading.GradeSubmissionAsync(benchReq);
}
sw.Stop();
Console.WriteLine($"100 lan goi gRPC Unary (cung may): {sw.ElapsedMilliseconds} ms");

// 3. Kiểm tra BT1: GetSubmissionHistory
Console.WriteLine("\n--- BT1: GetSubmissionHistory(SV001) ---");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
foreach (var r in history.Records)
{
    Console.WriteLine($"Bai {r.SubmissionId}: {r.Score} diem ({r.GradedAt})");
}
