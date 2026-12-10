using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var grading = new GradingService.GradingServiceClient(channel);

// BT2: dotnet run --project src/Submission.GrpcClient -- http://localhost:5101 watch SV001 [soGiayToiDa]
if (args.Length >= 3 && args[1] == "watch")
{
    var maxSeconds = args.Length > 3 ? int.Parse(args[3]) : 10;
    Console.WriteLine($"BT2 - WatchSubmissions({args[2]}): server streaming, toi da {maxSeconds}s");
    var events = 0;
    try
    {
        using var call = grading.WatchSubmissions(
            new WatchRequest { StudentId = args[2] },
            deadline: DateTime.UtcNow.AddSeconds(maxSeconds));
        await foreach (var r in call.ResponseStream.ReadAllAsync())
        {
            events++;
            Console.WriteLine($"[luong] bai {r.SubmissionId} cua {r.StudentId}: {r.Score} diem luc {r.GradedAt}");
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
    {
        Console.WriteLine($"=> luong nhan {events} su kien (chi bai cua {args[2]}), het han {maxSeconds}s -> {ex.StatusCode}, luong da huy.");
    }
    return;
}

Console.WriteLine($"(1) Goi gRPC truc tiep toi {gradingUrl}");
var answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
var req = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answer
};
var reply = await grading.GradeSubmissionAsync(req, deadline: DateTime.UtcNow.AddSeconds(3));
Console.WriteLine($"    submissionId={reply.SubmissionId} score={reply.Score} grader={reply.Grader}");
Console.WriteLine($"    feedback={reply.Feedback}");

Console.WriteLine("(2) BT1 - GetSubmissionHistory(SV001)");
var history = await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "SV001" });
foreach (var r in history.Records)
    Console.WriteLine($"    bai {r.SubmissionId}: {r.Score} diem luc {r.GradedAt}");
try
{
    await grading.GetSubmissionHistoryAsync(new HistoryRequest { StudentId = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"    student_id rong -> {ex.StatusCode}: {ex.Status.Detail}");
}

Console.WriteLine("(3) So kich thuoc noi dung goi tin");
var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
var reqJson = JsonSerializer.Serialize(new
{
    submissionId = req.SubmissionId, assignmentId = req.AssignmentId,
    studentId = req.StudentId, answerText = req.AnswerText
}, jsonOptions);
var replyJson = JsonSerializer.Serialize(new
{
    submissionId = reply.SubmissionId, score = reply.Score,
    feedback = reply.Feedback, grader = reply.Grader
}, jsonOptions);

// 5 byte khung gRPC (1 byte co nen + 4 byte do dai) + noi dung Protobuf
var pbReq = req.CalculateSize() + 5;
var pbReply = reply.CalculateSize() + 5;
var jsReq = Encoding.UTF8.GetByteCount(reqJson);
var jsReply = Encoding.UTF8.GetByteCount(replyJson);
Console.WriteLine($"    Yeu cau  : JSON {jsReq,4} | Protobuf {pbReq,3}");
Console.WriteLine($"    Phan hoi : JSON {jsReply,4} | Protobuf {pbReply,3}");
Console.WriteLine($"    Tong     : JSON {jsReq + jsReply,4} | Protobuf {pbReq + pbReply,3}");
Console.WriteLine($"    Protobuf (hex): {Convert.ToHexString(req.ToByteArray())}");
