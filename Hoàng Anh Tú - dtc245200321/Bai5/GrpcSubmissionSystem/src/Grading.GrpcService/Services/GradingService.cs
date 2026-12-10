using EduSubmit.Grpc;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService(GradingStore store) : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw InvalidArgument("student_id không được để trống.");

        var answer = request.AnswerText.Trim();
        var score = answer.Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };
        var feedback = score >= 8
            ? "Bài nộp có câu trả lời rõ ràng, đủ thông tin chính."
            : "Bài nộp cần bổ sung lập luận và ví dụ cụ thể hơn.";

        var record = new GradeRecord
        {
            SubmissionId = request.SubmissionId,
            AssignmentId = request.AssignmentId,
            StudentId = request.StudentId,
            Score = score,
            Feedback = feedback,
            GradedAt = Timestamp.FromDateTime(DateTime.UtcNow)
        };
        store.Add(record);

        Console.WriteLine($"[Grading] chấm bài {request.SubmissionId} của {request.StudentId}: {score} điểm");
        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = record.SubmissionId,
            Score = record.Score,
            Feedback = record.Feedback,
            Grader = "Grading.GrpcService"
        });
    }

    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw InvalidArgument("student_id không được để trống.");

        var reply = new HistoryReply { StudentId = request.StudentId };
        reply.Records.AddRange(store.History(request.StudentId));
        return Task.FromResult(reply);
    }

    public override async Task WatchSubmissions(
        WatchRequest request,
        IServerStreamWriter<GradeRecord> responseStream,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw InvalidArgument("student_id không được để trống.");

        var (id, reader) = store.Subscribe(request.StudentId);
        Console.WriteLine($"[Grading] bắt đầu theo dõi bài của {request.StudentId}.");
        try
        {
            await foreach (var record in reader.ReadAllAsync(context.CancellationToken))
                await responseStream.WriteAsync(record);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            // Client đã đóng luồng hoặc deadline đã hết.
        }
        finally
        {
            store.Unsubscribe(id);
            Console.WriteLine($"[Grading] đã đóng luồng theo dõi của {request.StudentId}.");
        }
    }

    private static RpcException InvalidArgument(string detail) =>
        new(new Status(StatusCode.InvalidArgument, detail));
}
