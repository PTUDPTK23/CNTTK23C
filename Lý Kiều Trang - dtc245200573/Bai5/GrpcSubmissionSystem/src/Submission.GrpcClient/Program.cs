using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Net.Client;

var gradingUrl = "http://localhost:5101";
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

Console.WriteLine($"Ket qua tu gRPC: Score = {reply.Score}, Feedback = {reply.Feedback}, Grader = {reply.Grader}");
Console.WriteLine();

// Do kich thuoc: 5 byte khung gRPC + noi dung Protobuf
var reqPb = req.CalculateSize() + 5;
var reqJson = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId,
    assignmentId = req.AssignmentId,
    studentId = req.StudentId,
    answerText = req.AnswerText
}));

var resPb = reply.CalculateSize() + 5;
var resJson = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
}));

Console.WriteLine("(3) So kich thuoc noi dung goi tin");
Console.WriteLine($"Yeu cau : JSON {reqJson} | Protobuf {reqPb}");
Console.WriteLine($"Phan hoi: JSON {resJson} | Protobuf {resPb}");
Console.WriteLine($"Tong    : JSON {reqJson + resJson} | Protobuf {reqPb + resPb}");
Console.WriteLine();

var bytes = Google.Protobuf.MessageExtensions.ToByteArray(req);
Console.WriteLine("Protobuf (hex):");
Console.WriteLine(Convert.ToHexString(bytes));
