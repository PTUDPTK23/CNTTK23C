using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);
var request = new GradeSubmissionRequest
{
    StudentId = "student-001",
    AnswerText = "This is a sample answer for comparing JSON and Protocol Buffers."
};

var reply = await client.GradeSubmissionAsync(request);
Console.WriteLine($"Grade: {reply.Score} - {reply.Feedback}");
var history = await client.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = request.StudentId });
Console.WriteLine($"History records: {history.Records.Count}");

var jsonRequest = JsonSerializer.SerializeToUtf8Bytes(new
{
    studentId = request.StudentId,
    answerText = request.AnswerText
});
var jsonReply = JsonSerializer.SerializeToUtf8Bytes(new
{
    score = reply.Score,
    feedback = reply.Feedback
});
var protobufRequestBytes = request.ToByteArray();
var protobufReplyBytes = reply.ToByteArray();

Console.WriteLine("One request/reply payload size comparison:");
Console.WriteLine($"JSON       request: {jsonRequest.Length} B, reply: {jsonReply.Length} B, total: {jsonRequest.Length + jsonReply.Length} B");
Console.WriteLine($"Protobuf   request: {protobufRequestBytes.Length} B, reply: {protobufReplyBytes.Length} B, total: {protobufRequestBytes.Length + protobufReplyBytes.Length} B");
Console.WriteLine($"JSON example: {Encoding.UTF8.GetString(jsonRequest)}");
