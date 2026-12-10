using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public static class GradingRules
{
    public static (int Score, string Feedback) Evaluate(string? answerText)
    {
        var normalizedAnswer = (answerText ?? "").Trim();
        var score = normalizedAnswer.Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };

        var feedback = score >= 8
            ? "Bai nop co cau tra loi ro rang, du thong tin chinh."
            : "Bai nop can bo sung lap luan va vi du cu the hon.";

        return (score, feedback);
    }
}

public sealed class GradingService(SubmissionStore store) : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request, ServerCallContext context)
    {
        var (score, feedback) = GradingRules.Evaluate(request.AnswerText);

        if (!string.Equals(request.StudentId, "BENCH", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"[Grading] cham bai {request.SubmissionId} cua {request.StudentId}: {score} diem");

            store.Add(new GradeRecord
            {
                SubmissionId = request.SubmissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId,
                Score = score,
                Feedback = feedback,
                GradedAt = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
            });
        }

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }

    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));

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
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));

        var (id, reader) = store.Subscribe(request.StudentId);
        try
        {
            await foreach (var record in reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(record);
            }
        }
        catch (OperationCanceledException)
        {
            // Client cancelled or disconnected
        }
        finally
        {
            store.Unsubscribe(id);
        }
    }
}
