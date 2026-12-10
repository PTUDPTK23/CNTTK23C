using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService(SubmissionStore store) : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        var (score, feedback) = GradingLogic.Grade(request.AnswerText);

        if (!string.Equals(request.StudentId, "BENCH", StringComparison.OrdinalIgnoreCase))
        {
            var record = new GradeRecord
            {
                SubmissionId = request.SubmissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId,
                Score = score,
                Feedback = feedback,
                GradedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };
            store.Record(record);

            Console.WriteLine(
                $"[Grading] cham bai {request.SubmissionId} cua {request.StudentId}: {score} diem");
        }

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = GradingLogic.GraderName
        });
    }

    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Thieu student_id."));
        }

        var reply = new HistoryReply { StudentId = request.StudentId };
        reply.Records.AddRange(store.History(request.StudentId));
        return Task.FromResult(reply);
    }

    public override async Task WatchSubmissions(
        WatchRequest request,
        IServerStreamWriter<GradeRecord> responseStream,
        ServerCallContext context)
    {
        var (id, reader) = store.Subscribe(request.StudentId);
        Console.WriteLine(
            $"[Grading] bat dau luong WatchSubmissions cho '{(string.IsNullOrWhiteSpace(request.StudentId) ? "*" : request.StudentId)}'");
        try
        {
            await foreach (var record in reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(record);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            store.Unsubscribe(id);
            Console.WriteLine(
                $"[Grading] ket thuc luong WatchSubmissions cho '{(string.IsNullOrWhiteSpace(request.StudentId) ? "*" : request.StudentId)}'");
        }
    }
}
