
using Grading;
using Grpc.Core;

namespace Grading.GrpcService.Services;

public class GradingServiceImpl : GradingService.GradingServiceBase
{
    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        int answerLength = request.AnswerText.Trim().Length;

        double score;
        string feedback;

        if (answerLength >= 80)
        {
            score = 10;
            feedback = "Bai lam rat day du.";
        }
        else if (answerLength >= 40)
        {
            score = 8;
            feedback = "Bai lam kha day du.";
        }
        else if (answerLength >= 12)
        {
            score = 6;
            feedback = "Bai lam dat yeu cau co ban.";
        }
        else
        {
            score = 3;
            feedback = "Bai lam con qua ngan.";
        }

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }
}
