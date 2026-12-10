
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Net.Client;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;

AppContext.SetSwitch(
    "System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport",
    true);

var gradingUrl = "http://localhost:5101";
var apiUrl = "http://localhost:5000";

// Tao du lieu bai nop
var answer = new string('A', 60);

var request = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

// Do kich thuoc request
var jsonRequest = JsonSerializer.SerializeToUtf8Bytes(new
{
    submissionId = 1001,
    assignmentId = 1,
    studentId = "SV001",
    answerText = answer
});

var protobufRequestSize = request.CalculateSize() + 5;

// Ket noi gRPC truc tiep
using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var reply = await grading.GradeSubmissionAsync(request);

// Do kich thuoc response
var jsonResponse = JsonSerializer.SerializeToUtf8Bytes(new
{
    submissionId = reply.SubmissionId,
    score = reply.Score,
    feedback = reply.Feedback,
    grader = reply.Grader
});

var protobufResponseSize = reply.CalculateSize() + 5;

// Do thoi gian REST/JSON: 100 lan
using var http = new HttpClient();
var stopwatch = Stopwatch.StartNew();

for (int i = 0; i < 100; i++)
{
    var response = await http.PostAsJsonAsync(
        apiUrl + "/api/submissions",
        new
        {
            assignmentId = 1,
            studentId = "SV001",
            answerText = answer
        });

    response.EnsureSuccessStatusCode();
}

stopwatch.Stop();
var restTime = stopwatch.ElapsedMilliseconds;

// Do thoi gian gRPC: 100 lan
stopwatch.Restart();

for (int i = 0; i < 100; i++)
{
    await grading.GradeSubmissionAsync(request);
}

stopwatch.Stop();
var grpcTime = stopwatch.ElapsedMilliseconds;

// In ket qua
Console.WriteLine("SO SANH KICH THUOC GOI TIN");
Console.WriteLine($"Yeu cau  : JSON {jsonRequest.Length} | Protobuf {protobufRequestSize}");
Console.WriteLine($"Phan hoi : JSON {jsonResponse.Length} | Protobuf {protobufResponseSize}");
Console.WriteLine();
Console.WriteLine("SO SANH THOI GIAN (100 LAN)");
Console.WriteLine($"REST/JSON: {restTime} ms");
Console.WriteLine($"gRPC     : {grpcTime} ms");
Console.WriteLine();
Console.WriteLine("Protobuf (hex):");
Console.WriteLine(Convert.ToHexString(request.ToByteArray()));
