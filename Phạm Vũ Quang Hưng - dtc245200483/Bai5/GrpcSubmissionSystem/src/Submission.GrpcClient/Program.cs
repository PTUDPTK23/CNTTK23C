using System.Diagnostics;
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);
Console.WriteLine($"Reply: SubmissionId={reply.SubmissionId}, Score={reply.Score}, Grader={reply.Grader}");
Console.WriteLine($"Feedback: {reply.Feedback}");

// Đo kích thước nội dung gói tin (5 byte khung gRPC + nội dung Protobuf)
var pbReqBytes = req.CalculateSize() + 5;
var pbReplyBytes = reply.CalculateSize() + 5;
var pbTotalBytes = pbReqBytes + pbReplyBytes;

var jsonReqBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));
var jsonReplyBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));
var jsonTotalBytes = jsonReqBytes + jsonReplyBytes;

Console.WriteLine($"Yeu cau  : JSON {jsonReqBytes} | Protobuf {pbReqBytes}");
Console.WriteLine($"Phan hoi : JSON {jsonReplyBytes} | Protobuf {pbReplyBytes}");
Console.WriteLine($"Tong     : JSON {jsonTotalBytes} | Protobuf {pbTotalBytes}");

// BT1: Goi GetSubmissionHistory cho SV001 va thu student_id rong
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"BT1 - GetSubmissionHistory({history.StudentId}): {history.Records.Count} ban ghi");
foreach (var rec in history.Records)
{
    Console.WriteLine($"  - bai {rec.SubmissionId} (assignment {rec.AssignmentId}): {rec.Score} diem luc {rec.GradedAt}");
}

try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"BT1 - student_id rong -> {ex.StatusCode} ({ex.Status.Detail})");
}

// Đo thời gian 100 lần gọi liên tiếp
var sw = Stopwatch.StartNew();
for (var i = 0; i < 100; i++)
{
    _ = await grading.GradeSubmissionAsync(req);
}
sw.Stop();
Console.WriteLine($"100 lan goi gRPC: {sw.ElapsedMilliseconds} ms");
