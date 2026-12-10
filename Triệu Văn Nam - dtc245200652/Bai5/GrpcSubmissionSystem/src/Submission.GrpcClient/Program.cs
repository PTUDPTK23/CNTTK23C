using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);

var sampleAnswer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var request = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = sampleAnswer
};

var reply = await client.GradeSubmissionAsync(request);
Console.WriteLine($"GradeSubmission -> Score: {reply.Score}, Grader: {reply.Grader}");
Console.WriteLine($"Feedback: {reply.Feedback}");

// Do kich thuoc yeu cau: JSON vs Protobuf (5 byte khung gRPC + payload)
var jsonPayload = JsonSerializer.Serialize(new
{
    submissionId = request.SubmissionId,
    assignmentId = request.AssignmentId,
    studentId = request.StudentId,
    answerText = request.AnswerText
});
var jsonBytes = Encoding.UTF8.GetByteCount(jsonPayload);
var pbBytes = request.CalculateSize() + 5;

var jsonReplyPayload = JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
});
var jsonReplyBytes = Encoding.UTF8.GetByteCount(jsonReplyPayload);
var pbReplyBytes = reply.CalculateSize() + 5;

Console.WriteLine($"Yeu cau : JSON {jsonBytes} byte | Protobuf {pbBytes} byte");
Console.WriteLine($"Phan hoi: JSON {jsonReplyBytes} byte | Protobuf {pbReplyBytes} byte");
Console.WriteLine($"Tong    : JSON {jsonBytes + jsonReplyBytes} byte | Protobuf {pbBytes + pbReplyBytes} byte");
Console.WriteLine($"Protobuf hex (request): {Convert.ToHexString(request.ToByteArray())}");
