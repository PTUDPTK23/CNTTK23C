namespace Submission.GrpcApi;

// JSON vao cua POST /api/submissions (cua truoc, huong may khach).
public record SubmitAssignmentRequest(int AssignmentId, string StudentId, string? AnswerText);

// JSON ra: dung chung cho ca duong gRPC va duong REST thuan (BT3).
public record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);

// JSON vao cua POST /api/grading (BT3: REST thuan, khong qua gRPC).
public record RestGradeRequest(int SubmissionId, int AssignmentId, string StudentId, string? AnswerText);

// JSON ra cua GET /api/students/{studentId}/history (boc BT1 GetSubmissionHistory).
public record HistoryItem(int SubmissionId, int AssignmentId, string StudentId, int Score, string Feedback, string GradedAt);

// Cung mot quy tac cham cho ca hai duong, de so sanh byte cho cong bang.
public static class GradingRules
{
    public static (int Score, string Feedback) Evaluate(string? answerText)
    {
        var normalized = (answerText ?? string.Empty).Trim();
        var score = normalized.Length switch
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
