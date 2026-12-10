using EduSubmit.Grpc;
using Grpc.Core;

public sealed class GradingService(SubmissionStore store)
    : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        var record = store.EvaluateAndRecord(
            request.SubmissionId,
            request.AssignmentId,
            request.StudentId,
            request.AnswerText,
            "Grading.GrpcService"
        );

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = record.SubmissionId,
            Score = record.Score,
            Feedback = record.Feedback,
            Grader = "Grading.GrpcService"
        });
    }

    // BT1: Tra ve lich su cham bai cua sinh vien
    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Thieu student_id.")
            );
        }

        var reply = new HistoryReply
        {
            StudentId = request.StudentId
        };
        reply.Records.AddRange(store.History(request.StudentId));
        return Task.FromResult(reply);
    }

    // BT2: Server streaming theo doi cac bai vua duoc cham cua sinh vien
    public override async Task WatchSubmissions(
        WatchRequest request,
        IServerStreamWriter<GradeRecord> responseStream,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Thieu student_id.")
            );
        }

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
            // May khach huy luong hoac het deadline
        }
        finally
        {
            store.Unsubscribe(id);
        }
    }
}
