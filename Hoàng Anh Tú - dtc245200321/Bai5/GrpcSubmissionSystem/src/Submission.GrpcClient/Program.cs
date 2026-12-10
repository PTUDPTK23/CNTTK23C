using System.Text.Json;
using System.Text.Json.Serialization;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
const string studentId = "SV001";
const string answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
const int assignmentId = 1;
const int submissionId = 1001;

using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);
var request = new GradeSubmissionRequest
{
    SubmissionId = submissionId,
    AssignmentId = assignmentId,
    StudentId = studentId,
    AnswerText = answer
};

try
{
    var reply = await client.GradeSubmissionAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"GradeSubmission({studentId}) -> score={reply.Score}, grader={reply.Grader}");
    Console.WriteLine(reply.Feedback);

    var history = await client.GetSubmissionHistoryAsync(
        new HistoryRequest { StudentId = studentId },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"GetSubmissionHistory({studentId}) -> {history.Records.Count} bài");
    foreach (var record in history.Records)
        Console.WriteLine($"  bài {record.SubmissionId}, assignment {record.AssignmentId}, {record.Score} điểm");

    var json = JsonSerializer.SerializeToUtf8Bytes(new
    {
        submissionId,
        assignmentId,
        studentId,
        answerText = answer
    }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    Console.WriteLine($"Kích thước nội dung request: JSON {json.Length} byte | Protobuf {request.CalculateSize()} byte");
    Console.WriteLine($"Ước tính gRPC gồm 5 byte prefix: {request.CalculateSize() + 5} byte (chưa tính HTTP/2 headers)");
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"gRPC {ex.StatusCode}: {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
