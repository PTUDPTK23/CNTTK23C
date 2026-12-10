using Grpc.Core;
using Grpc.Net.Client;
using GrpcSubmissionSystem.Grading;

var gradingUrl = args.Length > 0 ? args[0] : "http://localhost:5201";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var client = new GradingService.GradingServiceClient(channel);

Console.WriteLine($"[SubmissionClient] Ket noi GradingService tai {gradingUrl}");

var receipt = await client.SubmitAssignmentAsync(new SubmissionRequest
{
    StudentId = "SV001",
    AssignmentCode = "LAB05-GRPC",
    Content = "Hoan thanh GradingService, SubmissionApi va SubmissionClient bang gRPC."
});
Console.WriteLine($"Nhan bai: {receipt.SubmissionId} | Trang thai: {receipt.Status} | {receipt.Message}");

var grade = await client.GradeAssignmentAsync(new GradeRequest
{
    SubmissionId = receipt.SubmissionId,
    StudentId = "SV001",
    AssignmentCode = "LAB05-GRPC",
    Content = "Hoan thanh GradingService, SubmissionApi va SubmissionClient bang gRPC."
});
Console.WriteLine($"Ket qua cham: {grade.Score}/10 - {grade.Feedback}");

Console.WriteLine("Theo doi tien do cham bai (server streaming):");
using var stream = client.StreamGradingProgress(new StreamProgressRequest
{
    SubmissionId = receipt.SubmissionId,
    DelayMs = 200
});

await foreach (var ev in stream.ResponseStream.ReadAllAsync())
{
    Console.WriteLine($"  Buoc {ev.Step} [{ev.Stage}] ({ev.ProgressPercent}%): {ev.Detail}");
}

try
{
    await client.SubmitAssignmentAsync(new SubmissionRequest { StudentId = "", AssignmentCode = "" });
}
catch (RpcException ex)
{
    Console.WriteLine($"Kiem tra loi tham so -> {ex.StatusCode}: {ex.Status.Detail}");
}
