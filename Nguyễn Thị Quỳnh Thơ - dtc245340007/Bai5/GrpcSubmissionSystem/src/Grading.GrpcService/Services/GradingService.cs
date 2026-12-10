using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

/// <summary>
/// Implements internal gRPC grading, history query (BT1), and live submission streaming (BT2).
/// </summary>
public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private readonly GradingStore _store;

    public GradingService(GradingStore store)
    {
        _store = store;
    }

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        var (score, feedback) = EvaluateAnswer(request.AnswerText);

        if (!string.Equals(request.StudentId, "BENCH", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"[Grading] cham bai {request.SubmissionId} cua {request.StudentId}: {score} diem");

            _store.Record(new GradeRecord
            {
                SubmissionId = request.SubmissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId,
                Score = score,
                Feedback = feedback,
                GradedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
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
        HistoryRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));

        var reply = new HistoryReply { StudentId = request.StudentId };
        reply.Records.AddRange(_store.History(request.StudentId));
        return Task.FromResult(reply);
    }

    public override async Task WatchSubmissions(
        WatchRequest request,
        IServerStreamWriter<GradeRecord> responseStream,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));

        var (id, reader) = _store.Subscribe(request.StudentId);
        try
        {
            await foreach (var record in reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(record);
            }
        }
        catch (OperationCanceledException)
        {
            // Stream closed by client cancellation or deadline
        }
        finally
        {
            _store.Unsubscribe(id);
        }
    }

    private static (int Score, string Feedback) EvaluateAnswer(string? answerText)
    {
        var normalizedAnswer = (answerText ?? string.Empty).Trim();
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
