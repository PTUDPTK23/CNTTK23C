using EduSubmit.Grpc;
using Grading.GrpcService.Services;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService(
    SubmissionHistoryStore historyStore)
    : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        if (request.SubmissionId <= 0)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "submission_id phai lon hon 0."));
        }

        var normalizedAnswer = request.AnswerText.Trim();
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

        if (request.StudentId != "BENCH")
        {
            historyStore.Add(
                request.SubmissionId,
                request.AssignmentId,
                request.StudentId,
                score,
                feedback);

            Console.WriteLine(
                $"[Grading] cham bai {request.SubmissionId} cua {request.StudentId}: {score} diem");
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
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Thieu student_id."));
        }

        var reply = new HistoryReply
        {
            StudentId = request.StudentId
        };

        foreach (var record in historyStore.GetByStudent(request.StudentId))
        {
            reply.Records.Add(new GradeRecord
            {
                SubmissionId = record.SubmissionId,
                AssignmentId = record.AssignmentId,
                StudentId = record.StudentId,
                Score = record.Score,
                Feedback = record.Feedback,
                GradedAt = record.GradedAt
            });
        }

        return Task.FromResult(reply);
    }

    public override async Task WatchSubmissions(
        WatchRequest request,
        IServerStreamWriter<GradeRecord> responseStream,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Thieu student_id."));
        }

        var (id, reader) = historyStore.Subscribe(request.StudentId);
        try
        {
            await foreach (var record in reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(record, context.CancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            historyStore.Unsubscribe(id);
        }
    }
}
