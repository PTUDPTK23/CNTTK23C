using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);

var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

// 1. Goi GradeSubmission truc tiep va do kich thuoc goi tin (Buoc E7)
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await client.GradeSubmissionAsync(req);

var jsonReq = JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
});
var jsonReply = JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
});

var reqJsonBytes = Encoding.UTF8.GetByteCount(jsonReq);
var reqPbBytes = req.CalculateSize() + 5; // 5 byte frame gRPC
var repJsonBytes = Encoding.UTF8.GetByteCount(jsonReply);
var repPbBytes = reply.CalculateSize() + 5;

Console.WriteLine("=== SO KICH THUOC NOI DUNG GOI TIN (BUOC E7) ===");
Console.WriteLine($"Yeu cau : JSON {reqJsonBytes} B | Protobuf {reqPbBytes} B");
Console.WriteLine($"Phan hoi: JSON {repJsonBytes} B | Protobuf {repPbBytes} B");
Console.WriteLine($"Tong    : JSON {reqJsonBytes + repJsonBytes} B | Protobuf {reqPbBytes + repPbBytes} B");
Console.WriteLine($"Protobuf (hex): {Convert.ToHexString(Google.Protobuf.MessageExtensions.ToByteArray(req))[..32]}...\n");

// 2. Goi BT1: GetSubmissionHistory
Console.WriteLine("=== LICH SU CHAM BAI - BT1 (BUOC E8) ===");
var history = await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
Console.WriteLine($"Sinh vien: {history.StudentId} - Tong so bai: {history.Records.Count}");
foreach (var r in history.Records)
{
    Console.WriteLine($"  - Bai {r.SubmissionId} (Assignment {r.AssignmentId}): {r.Score} diem | {r.Feedback} [{r.GradedAt}]");
}

// 3. Kiem thu loi InvalidArgument khi student_id rong
try
{
    await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"\nTest student_id rong -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}