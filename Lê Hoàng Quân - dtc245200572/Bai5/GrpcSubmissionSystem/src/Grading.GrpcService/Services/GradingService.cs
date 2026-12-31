using System.Collections.Concurrent;
using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private readonly ILogger<GradingService> _logger;
    private readonly SubmissionHistoryStore _history;

    public GradingService(
        ILogger<GradingService> logger,
        SubmissionHistoryStore history)
    {
        _logger = logger;
        _history = history;
    }

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        var answer = (request.AnswerText ?? string.Empty).Trim();
        var score = answer.Length switch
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
            StudentId = request.StudentId,
            Score = score,
            Feedback = feedback,
            GradedAt = DateTime.UtcNow.ToString("O")
        };
        _history.Add(record);

        _logger.LogInformation(
            "GradeSubmission: submissionId={SubmissionId}, studentId={StudentId}, score={Score}",
            request.SubmissionId,
            request.StudentId,
            score);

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
                "student_id khong duoc de trong."));
        }

        var reply = new HistoryReply { StudentId = request.StudentId };
        foreach (var record in _history.Get(request.StudentId))
        {
            reply.Records.Add(record);
        }

        return Task.FromResult(reply);
    }
}

public sealed class SubmissionHistoryStore
{
    private readonly ConcurrentDictionary<string, ConcurrentBag<GradeRecord>> _history = new();

    public void Add(GradeRecord record)
    {
        _history.GetOrAdd(record.StudentId, _ => new ConcurrentBag<GradeRecord>())
            .Add(record);
    }

    public IReadOnlyCollection<GradeRecord> Get(string studentId)
    {
        return _history.TryGetValue(studentId, out var records)
            ? records.OrderByDescending(record => record.SubmissionId).ToArray()
            : Array.Empty<GradeRecord>();
    }
}
