namespace Grading.GrpcService.Services;

/// <summary>
/// Logic cham diem gia lap dung chung cho ca gRPC va REST endpoint so sanh (BT3).
/// </summary>
public static class GradingLogic
{
    public const string GraderName = "Grading.GrpcService";

    public static (int Score, string Feedback) Evaluate(string? answerText)
    {
        var normalizedAnswer = (answerText ?? string.Empty).Trim();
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

        return (score, feedback);
    }
}
