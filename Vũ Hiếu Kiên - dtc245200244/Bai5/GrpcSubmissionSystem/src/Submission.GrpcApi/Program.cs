using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

// Đăng ký 1 GrpcChannel dùng chung (Singleton) để tái sử dụng kết nối HTTP/2
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
// Đăng ký client stub gRPC qua DI để các endpoint tiêm trực tiếp
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

// Mã bài nộp tăng dần an toàn đa luồng, bắt đầu từ 1001
var nextSubmissionId = 1000;

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    HttpContext httpContext) =>
{
    if (request.AssignmentId <= 0)
    {
        return Results.BadRequest(new { error = "assignmentId phai lon hon 0." });
    }

    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new { error = "studentId khong duoc de trong." });
    }

    // Tránh lỗi NullReferenceException / ArgumentNullException (500) khi thiếu answerText
    if (request.AnswerText is null)
    {
        return Results.BadRequest(new { error = "Thieu truong answerText trong JSON." });
    }

    var submissionId = Interlocked.Increment(ref nextSubmissionId);
    var studentId = request.StudentId.Trim();
    var answerText = request.AnswerText;

    var grpcRequest = new GradeSubmissionRequest
    {
        SubmissionId = submissionId,
        AssignmentId = request.AssignmentId,
        StudentId = studentId,
        AnswerText = answerText
    };

    try
    {
        // Đặt deadline 3 giây và truyền token hủy từ HTTP request xuống gRPC nội bộ
        var reply = await gradingClient.GradeSubmissionAsync(
            grpcRequest,
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: httpContext.RequestAborted);

        return Results.Ok(new SubmissionResult(
            reply.SubmissionId,
            reply.Score,
            reply.Feedback,
            reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();

/// <summary>
/// DTO nhận dữ liệu JSON từ máy khách bên ngoài qua REST.
/// </summary>
public sealed record SubmitAssignmentRequest(
    int AssignmentId,
    string? StudentId,
    string? AnswerText);

/// <summary>
/// DTO trả kết quả chấm bài dạng JSON cho máy khách bên ngoài.
/// </summary>
public sealed record SubmissionResult(
    int SubmissionId,
    int Score,
    string Feedback,
    string Grader);
