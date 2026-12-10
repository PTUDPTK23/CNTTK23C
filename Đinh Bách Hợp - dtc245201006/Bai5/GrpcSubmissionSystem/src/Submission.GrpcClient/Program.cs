using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var req = new GradeSubmissionRequest
{
    SubmissionId = 1001, AssignmentId = 1, StudentId = "SV001", AnswerText = answer
};
var reply = await grading.GradeSubmissionAsync(req);
Console.WriteLine($"Diem: {reply.Score} - {reply.Feedback} ({reply.Grader})");

// Đo kích thước: Protobuf = nội dung + 5 byte khung gRPC
var pbReq = req.CalculateSize() + 5;
var pbRep = reply.CalculateSize() + 5;
var jsReq = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = 1001, assignmentId = 1, studentId = "SV001", answerText = answer
}));
var jsRep = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId, score = reply.Score,
    feedback = reply.Feedback, grader = reply.Grader
}));

Console.WriteLine();
Console.WriteLine("(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"Yeu cau : JSON {jsReq,4} | Protobuf {pbReq,4}");
Console.WriteLine($"Phan hoi: JSON {jsRep,4} | Protobuf {pbRep,4}");
Console.WriteLine($"Tong    : JSON {jsReq + jsRep,4} | Protobuf {pbReq + pbRep,4}");
Console.WriteLine($"Protobuf nho hon khoang {100 - 100.0 * (pbReq + pbRep) / (jsReq + jsRep):F0}%");
Console.WriteLine();
Console.WriteLine("Protobuf (hex): " + Convert.ToHexString(req.ToByteArray()));

// BT1: GetSubmissionHistory
Console.WriteLine();
Console.WriteLine("BT1 - GetSubmissionHistory(SV001)");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
foreach (var r in history.Records)
    Console.WriteLine($"  bai {r.SubmissionId}: {r.Score} diem luc {r.GradedAt}");
try { await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" }); }
catch (Grpc.Core.RpcException ex)
{
    Console.WriteLine($"  student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}