// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// Từ MSSV, chương trình sinh ra:
// - mã job bắt đầu từ <4 số cuối MSSV> x 100 + 1 (MSSV ...0572 -> 57201, 57202, ...)
// - tiền tố [MSSV] ở đầu mỗi dòng log
// - trường "student" trong mọi phản hồi JSON
// Tệp này được dùng chung cho WebApi và BackendWorker (xem <Compile Include=...> trong .csproj).
public static class StudentInfo
{
    public const string Mssv = "dtc245200572";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
