using System.Collections.Concurrent;
using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private readonly ILogger<GradingService> _logger;
    private static readonly ConcurrentDictionary<string, List<GradeRecord>> _historyByStudent = new();

    public GradingService(ILogger<GradingService> logger)
    {
        _logger = logger;
    }

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation(
            "Cham bai SubmissionId={SubmissionId}, AssignmentId={AssignmentId}, StudentId={StudentId}",
            request.SubmissionId,
            request.AssignmentId,
            request.StudentId);

        int score = CalculateScore(request.AnswerText);
        string feedback = score >= 50
            ? "Dat yeu cau co ban."
            : "Cau tra loi chua du do dai hoac con thieu noi dung.";
        string grader = "AutoGrader-v1";

        var record = new GradeRecord
        {
            SubmissionId = request.SubmissionId,
            AssignmentId = request.AssignmentId,
            StudentId = request.StudentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
        };

        var studentRecords = _historyByStudent.GetOrAdd(request.StudentId, _ => new List<GradeRecord>());
        lock (studentRecords)
        {
            studentRecords.Add(record);
        }

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = grader
        });
    }

    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation("Lay lich su cham bai cho StudentId={StudentId}", request.StudentId);

        var reply = new HistoryReply
        {
            StudentId = request.StudentId
        };

        if (_historyByStudent.TryGetValue(request.StudentId, out var studentRecords))
        {
            List<GradeRecord> snapshot;
            lock (studentRecords)
            {
                snapshot = studentRecords.ToList();
            }
            reply.Records.AddRange(snapshot);
        }

        return Task.FromResult(reply);
    }

    private static int CalculateScore(string? answerText)
    {
        if (string.IsNullOrWhiteSpace(answerText))
        {
            return 0;
        }

        int length = answerText.Trim().Length;
        if (length < 10) return 30;
        if (length < 25) return 60;
        if (length < 50) return 80;
        return 95;
    }
}