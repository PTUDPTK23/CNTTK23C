using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";
const string answer = "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};

try
{
    // (1) goi gRPC truc tiep, khong qua REST
    var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"(1) GradeSubmission -> score {reply.Score}, grader {reply.Grader}");
    Console.WriteLine($"    {reply.Feedback}");

    // (2) BT1: lich su
    var history = await grading.GetSubmissionHistoryAsync(
        new HistoryRequest { StudentId = "SV001" }, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"(2) GetSubmissionHistory(SV001): {history.Records.Count} ban ghi");
    foreach (var r in history.Records)
        Console.WriteLine($"    bai {r.SubmissionId}: {r.Score} diem luc {r.GradedAt}");

    // (3) do kich thuoc: noi dung JSON va Protobuf (+5 byte khung gRPC)
    var jsonReq = JsonSerializer.Serialize(new
    {
        submissionId = req.SubmissionId,
        assignmentId = req.AssignmentId,
        studentId = req.StudentId,
        answerText = req.AnswerText
    });
    var jsonRep = JsonSerializer.Serialize(new
    {
        submissionId = reply.SubmissionId,
        score = reply.Score,
        feedback = reply.Feedback,
        grader = reply.Grader
    });

    var pbReqSize = req.CalculateSize() + 5;
    var pbRepSize = reply.CalculateSize() + 5;
    var jsReqSize = Encoding.UTF8.GetByteCount(jsonReq);
    var jsRepSize = Encoding.UTF8.GetByteCount(jsonRep);

    Console.WriteLine();
    Console.WriteLine("(3) So kich thuoc noi dung goi tin");
    Console.WriteLine($"Yeu cau : JSON {jsReqSize,4} | Protobuf {pbReqSize,4}");
    Console.WriteLine($"Phan hoi: JSON {jsRepSize,4} | Protobuf {pbRepSize,4}");
    Console.WriteLine($"Tong    : JSON {jsReqSize + jsRepSize,4} | Protobuf {pbReqSize + pbRepSize,4}");
    Console.WriteLine($"Protobuf nho hon khoang {100 - 100.0 * (pbReqSize + pbRepSize) / (jsReqSize + jsRepSize):0}%");
    Console.WriteLine();
    Console.WriteLine("Protobuf (hex):");
    Console.WriteLine(Convert.ToHexString(req.ToByteArray()));
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}
