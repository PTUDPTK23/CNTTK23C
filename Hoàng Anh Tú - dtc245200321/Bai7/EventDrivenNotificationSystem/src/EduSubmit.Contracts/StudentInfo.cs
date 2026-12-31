// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// Họ và tên: Hoàng Anh Tú
// Mã bài nộp bắt đầu từ <4 số cuối MSSV> x 100 + 1  (MSSV ...0321 -> 32101, 32102, ...)
namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200321";

    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
