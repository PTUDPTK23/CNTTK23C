using System.Collections.Concurrent;
using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private static readonly ConcurrentDictionary<string, List<GradeRecord>> HistoryByStudent = new();
    private static readonly object HistoryLock = new();

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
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
            : "Bai nop can bo sung lap luan va vi du cu thể hon.";

        var record = new GradeRecord
        {
            SubmissionId = request.SubmissionId,
            AssignmentId = request.AssignmentId,
            StudentId = request.StudentId ?? string.Empty,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        if (!string.IsNullOrWhiteSpace(request.StudentId))
        {
            lock (HistoryLock)
            {
                var list = HistoryByStudent.GetOrAdd(request.StudentId, _ => new List<GradeRecord>());
                list.Add(record);
            }
        }

        Console.WriteLine($"[Grading] cham bai {request.SubmissionId} cua {request.StudentId}: {score} diem");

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
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));
        }

        var reply = new HistoryReply
        {
            StudentId = request.StudentId
        };

        if (HistoryByStudent.TryGetValue(request.StudentId, out var list))
        {
            lock (HistoryLock)
            {
                reply.Records.AddRange(list);
            }
        }

        return Task.FromResult(reply);
    }
}
