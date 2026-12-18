using System.Collections.Concurrent;
using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private static readonly ConcurrentBag<GradeRecord> _records = new();
    private static int _nextId = 1000;

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request, ServerCallContext context)
    {
        var subId = request.SubmissionId > 0
            ? request.SubmissionId
            : Interlocked.Increment(ref _nextId);

        var normalizedAnswer = (request.AnswerText ?? string.Empty).Trim();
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

        _records.Add(new GradeRecord
        {
            SubmissionId = subId,
            AssignmentId = request.AssignmentId,
            StudentId = request.StudentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        });

        Console.WriteLine($"[Grading] cham bai {subId} cua {request.StudentId}: {score} diem");

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = subId,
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
        var history = _records
            .Where(r => r.StudentId.Equals(request.StudentId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.SubmissionId);

        reply.Records.AddRange(history);
        return Task.FromResult(reply);
    }
}
