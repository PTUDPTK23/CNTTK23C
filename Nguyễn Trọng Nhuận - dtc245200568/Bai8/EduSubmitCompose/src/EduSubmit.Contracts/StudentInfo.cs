// ===== THÔNG TIN CÁ NHÂN - SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// Mã bài nộp bắt đầu từ <4 số cuối MSSV> x 100 + 1  (MSSV ...0568 -> 56801, 56802, ...)
namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200568";

    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
