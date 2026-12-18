using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

using var channel = GrpcChannel.ForAddress("http://localhost:5101");
var client = new GradingService.GradingServiceClient(channel);

var request = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = "gRPC dung hop dong .proto de tao client stub va server stub."
};

try
{
    var reply = await client.GradeSubmissionAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"SubmissionId: {reply.SubmissionId}");
    Console.WriteLine($"Score: {reply.Score}");
    Console.WriteLine($"Feedback: {reply.Feedback}");
    Console.WriteLine($"Grader: {reply.Grader}");

    var jsonRequest = JsonSerializer.Serialize(new
    {
        submissionId = request.SubmissionId,
        assignmentId = request.AssignmentId,
        studentId = request.StudentId,
        answerText = request.AnswerText
    });
    var jsonResponse = JsonSerializer.Serialize(new
    {
        submissionId = reply.SubmissionId,
        score = reply.Score,
        feedback = reply.Feedback,
        grader = reply.Grader
    });

    Console.WriteLine($"JSON request: {System.Text.Encoding.UTF8.GetByteCount(jsonRequest)} byte");
    Console.WriteLine($"Protobuf request payload: {request.CalculateSize()} byte");
    Console.WriteLine("Protobuf request with 5-byte gRPC frame: " +
        $"{request.CalculateSize() + 5} byte");
    Console.WriteLine($"JSON response: {System.Text.Encoding.UTF8.GetByteCount(jsonResponse)} byte");
    Console.WriteLine($"Protobuf response payload: {reply.CalculateSize()} byte");
    Console.WriteLine("Protobuf response with 5-byte gRPC frame: " +
        $"{reply.CalculateSize() + 5} byte");

    var history = await client.GetSubmissionHistoryAsync(
        new HistoryRequest { StudentId = "SV001" },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"History for SV001: {history.Records.Count} record(s)");
}
catch (RpcException ex)
{
    Console.WriteLine($"gRPC error: {ex.StatusCode} - {ex.Status.Detail}");
}
