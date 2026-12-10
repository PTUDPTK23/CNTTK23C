using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public sealed class GradingService(SubmissionHistory history) : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        var length = request.AnswerText.Trim().Length;
        var score = length >= 80 ? 10 : length >= 40 ? 8 : length >= 12 ? 6 : 3;
        var now = DateTimeOffset.UtcNow;
        var record = new GradeRecord
        {
            SubmissionId = Guid.NewGuid().ToString("N"),
            StudentId = request.StudentId,
            AnswerText = request.AnswerText,
            Score = score,
            SubmittedAtUtc = now.ToString("O")
        };

        history.Add(record);

        return Task.FromResult(new GradeSubmissionReply
        {
            Score = score,
            Feedback = $"Answer length after trimming: {length} characters."
        });
    }

    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "student_id is required."));
        }

        var reply = new HistoryReply();
        reply.Records.AddRange(history.ForStudent(request.StudentId));
        return Task.FromResult(reply);
    }
}
