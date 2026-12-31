// ===== THÔNG TIN CÁ NHÂN =====
// Mã bài nộp bắt đầu từ <4 số cuối MSSV> x 100 + 1 (1006 -> 100601, 100602, ...)
namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245201006";
    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}