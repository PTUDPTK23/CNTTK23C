
using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Net.Client;

const string gradingUrl = "http://localhost:5101";

// Dữ liệu gửi thử
var answer = "gRPC su dung hop dong proto de tao client stub va server stub, giup cac dich vu giao tiep voi nhau hieu qua.";

using var channel = GrpcChannel.ForAddress(gradingUrl);

var client = new GradingService.GradingServiceClient(channel);

var request = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

try
{
    // Gọi trực tiếp Grading gRPC Service
    var reply = await client.GradeSubmissionAsync(request);

    Console.WriteLine("===== KET QUA GOI GRPC =====");
    Console.WriteLine($"Submission ID: {reply.SubmissionId}");
    Console.WriteLine($"Score: {reply.Score}");
    Console.WriteLine($"Feedback: {reply.Feedback}");
    Console.WriteLine($"Grader: {reply.Grader}");

    // Tạo dữ liệu JSON tương đương để so sánh
    var jsonRequest = new
    {
        submissionId = request.SubmissionId,
        assignmentId = request.AssignmentId,
        studentId = request.StudentId,
        answerText = request.AnswerText
    };

    var jsonReply = new
    {
        submissionId = reply.SubmissionId,
        score = reply.Score,
        feedback = reply.Feedback,
        grader = reply.Grader
    };

    int jsonRequestSize = Encoding.UTF8.GetByteCount(
        JsonSerializer.Serialize(jsonRequest));

    int protobufRequestSize = request.CalculateSize() + 5;

    int jsonResponseSize = Encoding.UTF8.GetByteCount(
        JsonSerializer.Serialize(jsonReply));

    int protobufResponseSize = reply.CalculateSize() + 5;

    Console.WriteLine("\n===== SO SANH DUNG LUONG =====");
    Console.WriteLine(
        $"Request JSON:       {jsonRequestSize} bytes");
    Console.WriteLine(
        $"Request Protobuf:   {protobufRequestSize} bytes");
    Console.WriteLine(
        $"Response JSON:      {jsonResponseSize} bytes");
    Console.WriteLine(
        $"Response Protobuf:  {protobufResponseSize} bytes");

    Console.WriteLine("\n===== TONG KICH THUOC =====");
    Console.WriteLine(
        $"JSON:     {jsonRequestSize + jsonResponseSize} bytes");
    Console.WriteLine(
        $"Protobuf: {protobufRequestSize + protobufResponseSize} bytes");
}
catch (Exception ex)
{
    Console.WriteLine("Khong the goi Grading gRPC Service.");
    Console.WriteLine(ex.Message);
}
