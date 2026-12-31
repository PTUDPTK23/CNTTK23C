// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// MSSV: dtc245200533 (Phan Khắc Quang)
// Mã job bắt đầu từ <4 số cuối MSSV> x 100 + 1 (53301, 53302, ...)
public static class StudentInfo
{
    public const string Mssv = "dtc245200533";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
