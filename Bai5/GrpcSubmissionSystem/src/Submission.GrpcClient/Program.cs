using EduSubmit.Grpc;
using Grpc.Net.Client;

using var channel = GrpcChannel.ForAddress("http://localhost:5101");
var client = new GradingService.GradingServiceClient(channel);

Console.WriteLine("--- Test GradeSubmission ---");
var gradeReply = await client.GradeSubmissionAsync(new GradeSubmissionRequest
{
    SubmissionId = 101,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = "gRPC su dung HTTP/2 va Protocol Buffers de giao tiep nhanh giua cac service."
});
Console.WriteLine($"SubmissionId={gradeReply.SubmissionId}, Score={gradeReply.Score}, Grader={gradeReply.Grader}, Feedback={gradeReply.Feedback}");

Console.WriteLine("\n--- Test GetSubmissionHistory ---");
var historyReply = await client.GetSubmissionHistoryAsync(new HistoryRequest
{
    StudentId = "SV001"
});
Console.WriteLine($"StudentId={historyReply.StudentId}, TotalRecords={historyReply.Records.Count}");
foreach (var r in historyReply.Records)
{
    Console.WriteLine($"  - SubId={r.SubmissionId}, AssignId={r.AssignmentId}, Score={r.Score}, At={r.GradedAt}, Feedback={r.Feedback}");
}