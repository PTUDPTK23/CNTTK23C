using Grpc.Core;
using GrpcSubmissionSystem.Grading;

namespace GradingService.Services;

public class GradingServiceImpl : GrpcSubmissionSystem.Grading.GradingService.GradingServiceBase
{
    public override Task<SubmissionReceipt> SubmitAssignment(
        SubmissionRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AssignmentCode))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu StudentId hoac AssignmentCode."));
        }

        var submissionId = $"SUB-{Guid.NewGuid().ToString()[..8].ToUpper()}";
        Console.WriteLine($"[GradingService] Nhan bai nop {submissionId} tu {request.StudentId} ({request.AssignmentCode})");

        return Task.FromResult(new SubmissionReceipt
        {
            SubmissionId = submissionId,
            Status = "RECEIVED",
            Message = $"Da tiep nhan bai {request.AssignmentCode} cua sinh vien {request.StudentId}."
        });
    }

    public override Task<GradeResult> GradeAssignment(
        GradeRequest request,
        ServerCallContext context)
    {
        var lengthBonus = Math.Min(request.Content.Length / 20.0, 2.0);
        var score = Math.Round(Math.Min(10.0, 7.5 + lengthBonus), 2);
        var feedback = score >= 8.0
            ? "Bai lam day du, dung yeu cau."
            : "Bai lam dat yeu cau co ban, can bo sung chi tiet.";

        Console.WriteLine($"[GradingService] Cham diem {request.SubmissionId}: {score}");

        return Task.FromResult(new GradeResult
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback
        });
    }

    public override async Task StreamGradingProgress(
        StreamProgressRequest request,
        IServerStreamWriter<GradingProgressEvent> responseStream,
        ServerCallContext context)
    {
        var stages = new[]
        {
            ("VALIDATE", "Kiem tra dinh dang va thong tin bai nop", 25.0),
            ("COMPILE", "Kiem tra cau truc va bien dich", 50.0),
            ("TEST", "Chay cac bai kiem tra tu dong", 80.0),
            ("FINALIZE", "Tong hop ket qua cham diem", 100.0)
        };

        var delay = request.DelayMs > 0 ? request.DelayMs : 250;

        for (var i = 0; i < stages.Length; i++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            var (stage, detail, percent) = stages[i];
            await responseStream.WriteAsync(new GradingProgressEvent
            {
                Step = i + 1,
                Stage = stage,
                Detail = detail,
                ProgressPercent = percent
            });

            Console.WriteLine($"[GradingService] [{request.SubmissionId}] Buoc {i + 1}: {stage} ({percent}%)");
            await Task.Delay(delay, context.CancellationToken);
        }
    }
}
