
using System.Collections.Concurrent;
using EduSubmit.Grpc;
using Grpc.Core;

public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    // Luu lich su cham bai trong bo nho
    private static readonly ConcurrentBag<GradeRecord> History = new();

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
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

        Console.WriteLine(
            $"[Grading] cham bai {request.SubmissionId} cho {request.StudentId}");

        // Luu ket qua cham bai vao lich su
        History.Add(new GradeRecord
        {
            SubmissionId = request.SubmissionId,
            AssignmentId = request.AssignmentId,
            StudentId = request.StudentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTime.UtcNow.ToString("O")
        });

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }

    // BT1: Lay lich su nop bai theo ma sinh vien
    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        var records = History
            .Where(record => record.StudentId == request.StudentId)
            .OrderBy(record => record.GradedAt)
            .ToList();

        var reply = new HistoryReply
        {
            StudentId = request.StudentId
        };

        reply.Records.AddRange(records);

        Console.WriteLine(
            $"[Grading] tim thay {records.Count} bai nop cua {request.StudentId}");

        return Task.FromResult(reply);
    }
}
