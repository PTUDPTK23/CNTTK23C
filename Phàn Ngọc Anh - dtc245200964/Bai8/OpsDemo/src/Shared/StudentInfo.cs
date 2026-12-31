// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// Đổi "dtc245200964" thành MSSV của em (chữ thường). Sửa xong, sửa luôn MSSV trong tệp .env
// (cùng thư mục với compose.yaml) cho khớp.
// Từ MSSV, chương trình sinh ra:
//   - mã job bắt đầu từ <4 số cuối MSSV> x 100 + 1   (MSSV ...0457 -> 45701, 45702, ...)
//   - tiền tố [MSSV] ở đầu mỗi dòng log
//   - trường "student" trong mọi phản hồi JSON
// Tệp này được dùng chung cho WebApi và BackendWorker (xem <Compile Include=...> trong .csproj).
public static class StudentInfo
{
    public const string Mssv = "dtc245200964";

    public static int IdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
