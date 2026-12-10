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
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

var reply = await grading.GradeSubmissionAsync(req);
Console.WriteLine($"(1) Ket qua gRPC: submissionId={reply.SubmissionId}, score={reply.Score}, grader={reply.Grader}");
Console.WriteLine($"(2) Feedback: {reply.Feedback}");

// Do kich thuoc goi tin: 5 byte khung gRPC + noi dung Protobuf vs JSON
var reqPb = req.CalculateSize() + 5;
var reqJson = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));

var repPb = reply.CalculateSize() + 5;
var repJson = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine("\n(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"  Yeu cau : JSON {reqJson} B | Protobuf {reqPb} B ({reqPb * 100.0 / reqJson:F1}%)");
Console.WriteLine($"  Phan hoi: JSON {repJson} B | Protobuf {repPb} B ({repPb * 100.0 / repJson:F1}%)");
Console.WriteLine($"  Tong    : JSON {reqJson + repJson} B | Protobuf {reqPb + repPb} B ({(reqPb + repPb) * 100.0 / (reqJson + repJson):F1}%)");

var hex = BitConverter.ToString(req.ToByteArray()).Replace("-", "");
Console.WriteLine($"\nProtobuf (hex): {hex}");
