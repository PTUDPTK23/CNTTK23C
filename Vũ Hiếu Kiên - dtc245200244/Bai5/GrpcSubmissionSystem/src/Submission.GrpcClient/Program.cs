using System.Text;
using System.Text.Json;
using EduSubmit.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5101";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var gradingClient = new GradingService.GradingServiceClient(channel);

Console.WriteLine($"=== 1. GOI TRUC TIEP Grading.GrpcService TAI {gradingUrl} ===");

var sampleReq = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = "gRPC dung hop dong .proto de tao client stub va server stub."
};

var sampleReply = await gradingClient.GradeSubmissionAsync(
    sampleReq,
    deadline: DateTime.UtcNow.AddSeconds(3));

Console.WriteLine($"SubmissionId : {sampleReply.SubmissionId}");
Console.WriteLine($"Score        : {sampleReply.Score}");
Console.WriteLine($"Feedback     : {sampleReply.Feedback}");
Console.WriteLine($"Grader       : {sampleReply.Grader}");

Console.WriteLine();
Console.WriteLine("=== 2. KIEM THU XU LY LOI gRPC (DEADLINE VA UNAVAILABLE) ===");
try
{
    await gradingClient.GradeSubmissionAsync(
        sampleReq,
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Loi deadline qua han -> {ex.StatusCode}");
}

using (var badChannel = GrpcChannel.ForAddress("http://localhost:5999"))
{
    var badClient = new GradingService.GradingServiceClient(badChannel);
    try
    {
        await badClient.GradeSubmissionAsync(
            sampleReq,
            deadline: DateTime.UtcNow.AddSeconds(2));
    }
    catch (RpcException ex)
    {
        Console.WriteLine($"Loi cong sai (5999)  -> {ex.StatusCode}: {ex.Status.Detail}");
    }
}

Console.WriteLine();
Console.WriteLine("=== 3. DO KICH THUOC NOI DUNG GOI TIN: JSON VS PROTOBUF ===");
var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

var reqJson = JsonSerializer.Serialize(new
{
    submissionId = sampleReq.SubmissionId,
    assignmentId = sampleReq.AssignmentId,
    studentId = sampleReq.StudentId,
    answerText = sampleReq.AnswerText
}, jsonOptions);

var replyJson = JsonSerializer.Serialize(new
{
    submissionId = sampleReply.SubmissionId,
    score = sampleReply.Score,
    feedback = sampleReply.Feedback,
    grader = sampleReply.Grader
}, jsonOptions);

var reqJsonBytes = Encoding.UTF8.GetByteCount(reqJson);
var replyJsonBytes = Encoding.UTF8.GetByteCount(replyJson);
var totalJsonBytes = reqJsonBytes + replyJsonBytes;

// Khung gRPC gồm 5 byte header (1 byte nén + 4 byte độ dài) + dữ liệu Protobuf
var reqProtoBytes = sampleReq.CalculateSize() + 5;
var replyProtoBytes = sampleReply.CalculateSize() + 5;
var totalProtoBytes = reqProtoBytes + replyProtoBytes;
var ratioPercent = Math.Round((double)totalProtoBytes / totalJsonBytes * 100, 1);

Console.WriteLine($"Yeu cau  : JSON {reqJsonBytes} byte | Protobuf {reqProtoBytes} byte (payload {sampleReq.CalculateSize()} + 5 byte khung)");
Console.WriteLine($"Phan hoi : JSON {replyJsonBytes} byte | Protobuf {replyProtoBytes} byte (payload {sampleReply.CalculateSize()} + 5 byte khung)");
Console.WriteLine($"Tong     : JSON {totalJsonBytes} byte | Protobuf {totalProtoBytes} byte (Protobuf = {ratioPercent}% so voi JSON)");
Console.WriteLine($"Protobuf request hex: {Convert.ToHexString(sampleReq.ToByteArray())}");
Console.WriteLine();
Console.WriteLine("Giai thich ngan:");
Console.WriteLine("- Protobuf nho hon JSON vi ma hoa nhi phan va KHONG gui ten truong (chi gui so thu tu truong + kieu day + gia tri).");
Console.WriteLine("- Khong duoc tuy y doi so thu tu truong trong .proto vi hai ben giai ma dua tren field number, doi se lech/hong du lieu.");
Console.WriteLine("- gRPC khong luon nhanh hon REST trong moi tinh huong (vi du goi tuan tu goi nho tren cung may localhost do chi phi framing HTTP/2 + HPACK).");
