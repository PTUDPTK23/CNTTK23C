using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

/// <summary>
/// Dịch vụ chấm bài gRPC (nội bộ, cổng 5101), hỗ trợ GradeSubmission và BT1 GetSubmissionHistory.
/// </summary>
public sealed class GradingService(SubmissionHistoryStore store)
    : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        var normalizedAnswer = (request.AnswerText ?? string.Empty).Trim();
        var studentId = (request.StudentId ?? string.Empty).Trim();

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

        var record = new GradeRecord
        {
            SubmissionId = request.SubmissionId,
            AssignmentId = request.AssignmentId,
            StudentId = studentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };
        store.Add(record);

        Console.WriteLine($"[Grading] cham bai {request.SubmissionId} cua {studentId}: {score} diem");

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

        var studentId = request.StudentId.Trim();
        var reply = new HistoryReply { StudentId = studentId };
        reply.Records.AddRange(store.GetHistory(studentId));

        Console.WriteLine($"[Grading] truy van lich su cua {studentId}: {reply.Records.Count} ban ghi");

        return Task.FromResult(reply);
    }
}
